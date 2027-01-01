using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 128: long sorceries and instants of their own kind, permanents played from graveyard, exile and library, things that become copies, and what happens at the beginning of a step.</summary>
public sealed class Parcel128Tests : CardPlay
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
            foreach (var (part, all) in Picks.OrderByDescending(x => x.Key.Length).ToList())
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                {
                    // "yes>no": yes to the first such question, no from then on.
                    var (pick, later) = all.Split('>', 2) is [var once, var rest1] ? (once, rest1) : (all, null);
                    if (later is not null) Picks[part] = later;
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber when int.TryParse(pick, out var number): return new DecisionResponse(Number: number);
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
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
        Hush(game);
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
        game.Take(Abilities(game, walker, by).First(x => x.Text.Replace('−', '-').StartsWith(label)), by ?? P0);
        if (settle) Settle(game);
    }

    static CardDefinition Food(string name = "Pie") => Thing(name, "{1}", "Artifact") with { Subtypes = ["Food"] };

    static CardDefinition Of(string name, string type, string subtype, string cost = "{1}") => Thing(name, cost, type.Split(' ')) with { Subtypes = [subtype] };

    static void Give(Game game, ObjectId id, PlayerId to) => game.Emit(new ControlChanged(id, to));

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    static ObjectId Shelve(Game game, string card, PlayerId? of = null) => Put(game, card, of, Zone.Library);

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Energy;

    static void Charge(Game game, int energy) => game.Emit(new EnergyChanged(P0, energy - Energy(game)));

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>Has the next d20 come up as said.</summary>
    static void Load(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    /// <summary>From now on they answer as their <see cref="Do"/> does again.</summary>
    static void Hush(Game game)
    {
        foreach (var who in new[] { P0, P1 })
        {
            Of(game, who).Picks.Clear();
            Say(game, "Scry", "", who);
        }
    }

    /// <summary>Casts the other face of a card, its back or its adventure, for this mana.</summary>
    static ObjectId Back(Game game, ObjectId card, string mana, bool settle = true)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card && x.Alternative == Game.BackFaceCast);
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card && x.Alternative == Game.BackFaceCast), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static string Attackers(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());

    /// <summary>What is waiting on the stack is done, and until then each choice is this one.</summary>
    static void Settle(Game game, string pick, PlayerId? who = null)
    {
        Say(game, "", pick, who);
        Settle(game);
        Hush(game);
    }

    static string Called(Game game, ObjectId id) => game.State.Object(id).Card.Name.Split(" // ")[0];

    /// <summary>Puts cards on top of a library, the first one topmost, each as <see cref="Card"/> reads it.</summary>
    static ObjectId[] Pile(Game game, string cards, PlayerId? of = null) => [.. cards.Split(", ").Reverse().Select(x => Top(game, Card(x), of)).ToArray().Reverse()];

    /// <summary>The choices of objects or players so far, as the names offered by each.</summary>
    static string Offers(Game game, PlayerId? who = null) => string.Join(" / ", Of(game, who).Offers.Select(x => x.Names));

    static void PlayBack(Game game, ObjectId land)
    {
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land && x.Back), P0);
        Settle(game);
    }

    [Theory]
    [InlineData("Big|Foe", "Big field; Small library; Foe d4; Other d0", "Forest,Forest,Forest,Forest,Shock,Small", "Big,Small / Foe,Other")]
    [InlineData("no", "Big library; Small library; Foe d0; Other d0", "Big,Forest,Forest,Forest,Forest,Shock,Small", "")]
    public void Viviens_Invocation_finds_a_creature_that_strikes_one_of_theirs(string pick, string after, string under, string offers)
    {
        var game = Start();
        Lay(game, "their Foe 5/5, their Other 5/5, Mine 5/5");
        Pile(game, "Forest, Small 1/1, Big 4/4, Shock, Forest, Forest, Forest, Deep 9/9");
        Say(game, "", pick);
        Play(game, "Vivien's Invocation", "{5}{G}{G}");
        Assert.Equal((offers, under, "Deep"), (Offers(game), Bottoms(game, under.Split(',').Length), Tops(game, 1)));
        Shows(game, after + "; Mine d0");
    }

    [Fact]
    public void Viviens_Invocation_reads_the_power_as_it_last_was()
    {
        var game = Start(new Do("Big|Foe"));
        Lay(game, "their Foe 9/9");
        Pile(game, "Big 4/4, Forest, Forest, Forest, Forest, Forest, Forest");
        Play(game, "Vivien's Invocation", "{5}{G}{G}", settle: false);
        ResolveTop(game);
        game.Emit(new CountersChanged(Id(game, "Big"), "+1/+1", 2));
        game.MoveToZone(Id(game, "Big"), Zone.Graveyard);
        Settle(game);
        Shows(game, "Big grave; Foe d6");
    }

    [Theory]
    [InlineData("Shock|P1", "Shock grave; Thunder hand; Ox bottom; their life 18")]
    [InlineData("no", "Shock hand; Thunder hand; Ox bottom; their life 20")]
    public void Muse_Vortex_casts_a_cheap_spell_and_keeps_the_others(string pick, string after)
    {
        var game = Start();
        Pile(game, "Shock, Thunder is Instant {4}, Ox 2/2, Under is Instant");
        Say(game, "", pick);
        As(game, "Muse Vortex", "{3}{U}{U}");
        Shows(game, after + "; Under top; Muse Vortex grave");
    }

    [Fact]
    public void Muse_Vortex_counts_with_X()
    {
        var game = Start(new Do("Thunder"));
        Pile(game, "Shock, Thunder is Instant {4}, Ox 2/2, Under is Instant {5}, Deep 1/1");
        As(game, "Muse Vortex", "{4}{U}{U}");
        Assert.Equal("Shock,Thunder", Offer(game));
        Shows(game, "Thunder grave; Shock hand; Under hand; Ox bottom; Deep top");
    }

    [Theory]
    [InlineData(5, "Idol is Artifact, Ox 2/2, Shock, Forest, Elk 2/2", "Ox", "Ox field; Idol hand; Shock hand; Forest hand; Elk grave")]
    [InlineData(5, "Idol is Artifact, Ox 2/2, Shock, Forest, Elk 2/2", "", "Ox hand; Idol hand; Shock hand; Forest hand; Elk grave")]
    [InlineData(4, "Idol is Artifact, Ox 2/2, Shock, Elk 2/2", "Ox", "Ox hand; Idol hand; Shock hand; Elk grave")]
    [InlineData(5, "Idol is Artifact-Creature, Ox 2/2, Shock, Forest, Elk 2/2", "Idol", "Idol field; Ox hand; Shock hand; Forest hand; Elk grave")]
    public void Portent_of_Calamity_exiles_one_card_of_each_type(int x, string cards, string cast, string after)
    {
        var game = Start();
        Pile(game, cards + ", Under 1/1");
        Say(game, "choose cards", "Idol|Ox|Shock|Forest|Elk>" + cast);
        Say(game, "cast Ox", cast == "" ? "no" : "yes");
        Say(game, "cast a spell", cast == "" ? "no" : "yes");
        As(game, "Portent of Calamity", $"{{{x}}}{{U}}");
        Shows(game, after + "; Under top; life 20; their life 20");
    }

    [Theory]
    [InlineData("P1", "Foe", "their life 20; Foe d3; Jace Beleren loyalty=3", "Foe")]
    [InlineData("P1", "no", "their life 17; Foe d0; Jace Beleren loyalty=3", "Foe")]
    [InlineData("Jace Beleren", "Foe", "their life 20; Foe d3; Jace Beleren loyalty=3", "Foe")]
    [InlineData("Jace Beleren", "no", "their life 20; Foe d0; Jace Beleren grave", "Foe")]
    public void Flaming_Gambit_may_be_met_by_a_creature(string target, string answer, string after, string offered)
    {
        var game = Start(new Do(target));
        Lay(game, "their Foe 1/5, their Jace Beleren, Mine 1/5");
        Count(game, Id(game, "Jace Beleren"), "loyalty", 3 - Counters(game, Id(game, "Jace Beleren"), "loyalty"));
        Say(game, "", answer, P1);
        As(game, "Flaming Gambit", "{3}{R}");
        Assert.Equal(offered, Offer(game, "", P1));
        Shows(game, after + "; Mine d0; life 20; Flaming Gambit grave");
    }

    [Fact]
    public void Flaming_Gambit_flashes_back()
    {
        var game = Start(new Do("P0"));
        Lay(game, "Mine 1/5, their Foe 1/5");
        var it = Grave(game, "Flaming Gambit");
        Assert.False(For(game, it, "{R}", "with flashback"));
        As(game, it, "{2}{R}{R}", "with flashback");
        Shows(game, "Mine d2; Foe d0; life 20; Flaming Gambit exile");
    }

    [Fact]
    public void Soulfire_Eruption_exiles_a_card_for_each_target()
    {
        var game = Start(new Do("Mine|Foe|P1"));
        Lay(game, "their Foe 9/9, Mine 9/9, their Idle 9/9");
        Pile(game, "Ox 2/2 {3}, Elk 2/2 {5}, Forest, Under 1/1");
        Play(game, "Soulfire Eruption", "{6}{R}{R}{R}");
        // Yours first, then theirs in the order you like.
        Shows(game, "Mine d3; Idle d0; Under top; Ox exile; Elk exile; Forest exile");
        Assert.Equal(5, Damage(game, Id(game, "Foe")) + 20 - Life(game, P1));
        var (ox, elk, forest) = (Id(game, "Ox"), Id(game, "Elk"), game.P0().Exile.Single(x => game.State.Object(x).Card.Name == "Forest"));
        Assert.Equal((false, true, true), (Playable(game, ox, "{2}"), Playable(game, ox, "{3}"), Playable(game, forest)));
        As(game, ox, "{3}");
        Shows(game, "Ox field");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((true, true), (Playable(game, elk, "{5}"), Playable(game, forest)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false), (Playable(game, elk, "{5}"), Playable(game, forest)));
    }

    [Fact]
    public void Mimeofacture_takes_the_same_card_from_their_library()
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 2/2, their Rock is Artifact, Mine 2/2");
        var (foe, rock) = (Put(game, Card("Foe 2/2"), P1, Zone.Library), Put(game, Card("Rock is Artifact"), P1, Zone.Library));
        var cast = game.Log.Count;
        Play(game, "Mimeofacture", "{3}{U}");
        Assert.Equal("Foe,Rock", Of(game).Offers[0].Names);
        Assert.Equal(("Battlefield,Library", P0, P1), (Zones(game, foe, rock), game.State.Object(foe).Controller, game.State.Object(foe).Owner));
        // They shuffle, not you.
        Assert.Equal(P1, game.Log.Skip(cast).OfType<LibraryShuffled>().Single().Player);
    }

    [Fact]
    public void Mimeofacture_replicated_takes_two()
    {
        var game = Start();
        Lay(game, "their Foe 2/2, their Rock is Artifact");
        var (foe, rock) = (Put(game, Card("Foe 2/2"), P1, Zone.Library), Put(game, Card("Rock is Artifact"), P1, Zone.Library));
        Say(game, "target", "Foe>Rock");
        Say(game, "Mimeofacture", "Foe>Rock");
        As(game, "Mimeofacture", "{6}{U}{U}");
        Assert.Equal((P0, P0), (game.State.Object(foe).Controller, game.State.Object(rock).Controller));
        Shows(game, "Mimeofacture grave");
    }

    [Theory]
    [InlineData("field")]
    [InlineData("gone")]
    public void Mystic_Reflection_has_what_enters_next_be_the_chosen_creature(string chosen)
    {
        var game = Start(new Do("Serra Angel"));
        Lay(game, "their Serra Angel");
        Put(game, "Hazoret the Fervent", P1);
        Play(game, "Mystic Reflection", "{1}{U}");
        Assert.Equal("Serra Angel", Offer(game));
        if (chosen == "gone") Dies(game, Id(game, "Serra Angel"));
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        var ox = Cast(game, Card("Ox 1/1"));
        var elk = Cast(game, Card("Elk 1/1"));
        Assert.Equal(("4/4 White Creature Angel", "1/1 Green Creature Bear"), (Looks(game, ox), Looks(game, elk)));
        Shows(game, "Rock field");
    }

    [Fact]
    public void Mystic_Reflection_changes_all_that_enter_together_and_only_this_turn()
    {
        var game = Start(new Do("Serra Angel"));
        Lay(game, "their Serra Angel");
        Play(game, "Mystic Reflection", "{1}{U}");
        Cast(game, "Raise the Alarm");
        Assert.Equal("4/4 White Creature Angel, 4/4 White Creature Angel", Made(game));
        Play(game, "Mystic Reflection", "{1}{U}");
        Turn(game, P1);
        Assert.Equal("1/1 Green Creature Bear", Looks(game, Cast(game, Card("Ox 1/1"), P1)));
    }

    [Fact]
    public void Mystic_Reflection_is_foretold()
    {
        var game = Start(new Do("Serra Angel"));
        Lay(game, "their Serra Angel");
        var it = Held(game, "Mystic Reflection");
        As(game, it, "{2}", "foretell");
        Assert.False(For(game, it, "{U}", "foretold"));
        Turn(game, P1);
        Assert.False(For(game, it, "", "foretold"));
        As(game, it, "{U}", "foretold");
        Assert.Equal("4/4 White Creature Angel", Looks(game, Cast(game, Card("Ox 1/1"), P1)));
    }

    [Fact]
    public void Glyph_of_Delusion_keeps_what_a_Wall_blocked_tapped()
    {
        var game = Start(new Do("Wall of Stone|Foe"));
        var ids = Lay(game, "Wall of Stone, Mine 1/9, their Foe 2/3, their Other 2/3");
        Assert.False(Playable(game, Held(game, "Glyph of Delusion"), "{U}"));
        Turn(game, P1);
        Declare(game, ids[2], ids[3]);
        Blocks(game, (ids[0], ids[2]), (ids[1], ids[3]));
        As(game, "Glyph of Delusion", "{U}");
        Assert.DoesNotContain("Other", Offers(game));
        Strike(game);
        Shows(game, "Foe glyph=2; Other glyph=0; Foe tapped; Other tapped");
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Shows(game, "Foe glyph=2");
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Shows(game, "Foe glyph=1; Foe tapped; Other untapped");
        Turn(game, P0);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Shows(game, "Foe glyph=0; Foe tapped");
        Turn(game, P0);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Shows(game, "Foe glyph=0; Foe untapped");
    }

    [Theory]
    [InlineData(11, "life 20; their life 18")]
    [InlineData(12, "life 20; their life 16")]
    public void Wylls_Reversal_turns_a_spell_around_and_copies_it_on_fifteen(int roll, string after)
    {
        var game = Start(new Do("Shock|P1"), new Do("P0"));
        Lay(game, "Mine 3/3, Small 1/1, their Foe 9/9");
        Cast(game, Card("Trick is Instant"), P1, settle: false);
        As(game, "Shock", "{R}", by: P1, settle: false);
        Load(game, roll);
        As(game, "Wyll's Reversal", "{2}{R}");
        Assert.Equal("Shock", Of(game).Offers[0].Names);
        Shows(game, after);
    }

    [Fact]
    public void Wylls_Reversal_takes_an_ability_too_and_may_leave_the_targets()
    {
        var game = Start(new Do("Prodigal Sorcerer|P1"), new Do("P0"));
        Lay(game, "their Prodigal Sorcerer");
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}", by: P1, settle: false);
        Load(game, 20);
        Say(game, "new target", "no");
        As(game, "Wyll's Reversal", "{2}{R}");
        Shows(game, "life 18; their life 20");
    }

    [Theory]
    [InlineData("Serra Angel", "Llanowar Elves", "1/1 Green Creature Druid Elf Spirit, 1/1 White Creature Angel Spirit", "grave")]
    [InlineData("Shock", "Llanowar Elves", "1/1 Green Creature Druid Elf Spirit", "grave")]
    [InlineData("Shock", "Forest", "", "hand")]
    public void Haunting_Imitation_makes_Spirits_of_the_top_cards(string mine, string theirs, string made, string spell)
    {
        var game = Start();
        Pile(game, mine);
        Pile(game, theirs, P1);
        Play(game, "Haunting Imitation", "{2}{U}");
        Assert.Equal((made, "", mine, theirs), (Made(game), Made(game, P1), Tops(game, 1), Tops(game, 1, P1)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        Shows(game, "Haunting Imitation " + spell);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ignite_the_Future_exiles_three_to_play_for_free_from_the_graveyard(bool back)
    {
        var game = Start();
        Pile(game, "Ox 2/2 {3}, Elk 2/2 {3}, Forest, Under 1/1");
        if (back)
        {
            var it = Grave(game, "Ignite the Future");
            Assert.False(For(game, it, "{7}", "with flashback"));
            As(game, it, "{7}{R}", "with flashback");
        }
        else Play(game, "Ignite the Future", "{3}{R}");
        var (ox, elk, forest) = (Id(game, "Ox"), Id(game, "Elk"), game.P0().Exile.Single(x => game.State.Object(x).Card.Name == "Forest"));
        Assert.Equal((back, true, true), (Playable(game, ox), Playable(game, ox, "{3}"), Playable(game, forest)));
        As(game, ox, back ? "" : "{3}");
        Land(game, forest);
        Shows(game, $"Ox field; Forest field; Under top; Ignite the Future {(back ? "exile" : "grave")}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((back, true), (Playable(game, elk), Playable(game, elk, "{3}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, elk, "{3}"));
    }

    [Theory]
    [InlineData(2, "Foe", 0, "Foe d2; Other d0")]
    [InlineData(5, "Foe|Other", 4, "Foe d4; Other d1")]
    [InlineData(6, "Foe|Other", 5, "Foe d5; Other d7")]
    [InlineData(6, "Foe", 0, "Foe d12; Other d0")]
    public void Shatterskull_Smashing_deals_twice_from_six_on(int x, string targets, int first, string after)
    {
        var game = Start();
        Lay(game, "their Foe 1/20, their Other 1/20, Forest");
        Say(game, "", targets);
        Say(game, "how much", $"{first}");
        Say(game, "damage", $"{first}");
        Say(game, "X", $"{x}");
        As(game, "Shatterskull Smashing // Shatterskull, the Hammer Pass", $"{{{x}}}{{R}}{{R}}");
        Shows(game, after + "; their life 20; Shatterskull Smashing grave");
    }

    [Theory]
    [InlineData("yes", "untapped", 17)]
    [InlineData("no", "tapped", 20)]
    public void Shatterskull_the_Hammer_Pass_is_untapped_for_three_life(string pays, string state, int life)
    {
        var game = Start();
        var it = Held(game, "Shatterskull Smashing // Shatterskull, the Hammer Pass");
        Say(game, "", pays);
        PlayBack(game, it);
        Assert.Equal((state, life, "R", "Colorless Land"), (Tapped(game, it) ? "tapped" : "untapped", Life(game), TapsFor(game, it), Looks(game, it)));
    }

    [Fact]
    public void Suspend_puts_a_creature_off_for_two_of_its_owners_turns()
    {
        var game = Start(new Do("Foe"));
        var foe = Lay(game, "their Foe 2/2, Mine 2/2")[0];
        Give(game, foe, P0);
        Play(game, "Suspend", "{U}");
        Shows(game, "Foe exile; Foe time=2");
        Turn(game, P0, Step.Upkeep);
        Shows(game, "Foe time=2");
        Turn(game, P1, Step.Upkeep);
        Shows(game, "Foe exile; Foe time=1");
        Turn(game, P0);
        Turn(game, P1, Step.Upkeep);
        Shows(game, "Foe field; Foe theirs; Foe +Haste");
    }

    [Fact]
    public void Suspend_lets_its_owner_decline()
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 2/2");
        Play(game, "Suspend", "{U}");
        Say(game, "", "no", P1);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0);
        Turn(game, P1, Step.Upkeep);
        Shows(game, "Foe exile; Foe time=0");
    }

    [Theory]
    [InlineData("no", 20, "A,B,C,D,E")]
    [InlineData("yes>no", 19, "F,G,H,I,J")]
    [InlineData("yes>yes>no", 18, "Forest,Forest,K,L,M")]
    public void Lim_Duls_Vault_looks_on_for_one_life_a_time(string pays, int life, string top)
    {
        var game = Start();
        Pile(game, "A 1/1, B 1/1, C 1/1, D 1/1, E 1/1, F 1/1, G 1/1, H 1/1, I 1/1, J 1/1, K 1/1, L 1/1, M 1/1");
        Say(game, "life", pays);
        Say(game, "top", top.Split(',')[4]);
        Play(game, "Lim-Dûl's Vault", "{U}{B}");
        Assert.Equal((life, top, 53), (Life(game), string.Join(",", Tops(game, 5).Split(',').Order()), Library(game)));
        // The others were put on the bottom and shuffled.
        if (life == 19) Assert.NotEqual("A,B,C,D,E", Bottoms(game, 5));
    }

    [Fact]
    public void Ultimate_Magic_Meteor_from_the_hand_only_burns_creatures()
    {
        var game = Start();
        Lay(game, "their Foe 7/7, their Big 8/8, Mine 2/2, their Rock is Artifact, their Forest");
        Play(game, "Ultimate Magic: Meteor", "{5}{R}");
        Shows(game, "Foe grave; Big d7; Mine grave; Rock field; Forest field; their life 20");
    }

    [Theory]
    [InlineData("Rock", "Rock grave; Plains field")]
    [InlineData("Plains", "Rock field; Plains grave")]
    public void Ultimate_Magic_Meteor_foretold_destroys_an_artifact_or_land_too(string pick, string after)
    {
        var game = Start(new Do(pick));
        Lay(game, "their Foe 7/7, their Rock is Artifact, their Plains, their Charm is Enchantment, Stone is Artifact, Sanctum of Ugin");
        var it = Held(game, "Ultimate Magic: Meteor");
        As(game, it, "{2}", "foretell");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, it, "{6}", "foretold"));
        As(game, it, "{5}{R}", "foretold");
        Assert.Equal("Plains,Rock", Offer(game));
        Shows(game, after + "; Foe grave; Charm field; Stone field; Sanctum of Ugin field");
    }

    [Fact]
    public void Recursive_Recruitment_musters_two_Cadets_and_stronger_ones_from_the_graveyard()
    {
        var game = Start();
        Lay(game, "Mine 2/2, 6 grave Shock");
        var it = Play(game, "Recursive Recruitment", "{2}{U}{B}");
        Assert.Equal("2/2 Colorless Creature Soldier Wizard, 2/2 Colorless Creature Soldier Wizard", Made(game));
        Assert.Equal(2, On(game, "Cadet"));
        // Six cards are left in the graveyard as it is cast from there.
        Assert.False(For(game, it, "{6}{U}{U}", "with flashback"));
        As(game, it, "{6}{U}{B}", "with flashback");
        Assert.Equal("0,0,2,2", Counted(game, "+1/+1", [.. Tokens(game).Select(x => x.Id)]));
        Shows(game, "Mine x0; Recursive Recruitment exile");
    }

    [Theory]
    [InlineData("yes", 18)]
    [InlineData("no", 20)]
    public void Mizzixs_Mastery_casts_a_copy_of_a_spell_in_the_graveyard(string casts, int life)
    {
        var game = Start(new Do("Shock|P1", no: casts == "no" ? "" : null));
        Lay(game, "grave Shock, grave Opt, grave Ox 2/2, their grave Lightning Bolt");
        if (casts == "no") Say(game, "cast", "no");
        Play(game, "Mizzix's Mastery", "{3}{R}");
        Assert.Equal("Opt,Shock", Of(game).Offers[0].Names);
        Shows(game, $"their life {life}; Shock exile; Opt grave; Lightning Bolt grave; Mizzix's Mastery exile");
    }

    [Fact]
    public void Mizzixs_Mastery_overloaded_casts_them_all()
    {
        var game = Start(new Do("P1"));
        Lay(game, "grave Shock, grave Lightning Bolt, grave Ox 2/2, their grave Opt");
        Way(game, "Mizzix's Mastery", "{5}{R}{R}{R}", "with overload");
        Shows(game, "their life 15; Shock exile; Lightning Bolt exile; Ox grave; Opt grave; Mizzix's Mastery exile");
        Assert.DoesNotContain(game.State.All, x => x.Card.Name == "Shock" && x.IsToken);
    }

    [Theory]
    [InlineData("", "Foe d2; Mine d2; Runt grave; tokens 1")]
    [InlineData("Host 1/1 Army", "Foe d3; Mine d3; Runt grave; Host 3/3; Host x2; Host d0; tokens 0")]
    public void Widespread_Brutality_amasses_and_burns_all_but_Armies(string army, string after)
    {
        var game = Start();
        Lay(game, "their Foe 4/4, Mine 4/4, their Runt 2/2, their Rival 1/1 Army" + (army == "" ? "" : ", " + army));
        Play(game, "Widespread Brutality", "{1}{B}{R}{R}");
        Shows(game, after + "; Rival d0; Rival x0");
        Assert.Contains("Zombie", army == "" ? Made(game) : Looks(game, Id(game, "Host")));
        if (army == "") Assert.Equal("2/2 Black Creature Army Zombie", Made(game));
    }

    [Theory]
    [InlineData("P1", "{2}{B}{B}{B}{R}{R}", "life 22; their life 16")]
    [InlineData("Foe", "{2}{B}{B}{B}{B}", "life 21; Foe grave")]
    [InlineData("Big", "{2}{B}{B}{B}{B}", "life 23; Big d3")]
    [InlineData("Big", "{2}{B}{R}{R}{R}", "life 20; Big d3")]
    [InlineData("Jace Beleren", "{2}{B}{B}{B}{B}{B}", "life 23; Jace Beleren grave")]
    public void Soul_Burn_gives_life_for_black_mana_up_to_what_was_there(string target, string mana, string after)
    {
        var game = Start(new Do(target));
        Lay(game, "their Foe 1/1, their Big 9/9, their Jace Beleren");
        Count(game, Id(game, "Jace Beleren"), "loyalty", 3 - Counters(game, Id(game, "Jace Beleren"), "loyalty"));
        As(game, "Soul Burn", mana);
        Shows(game, after);
    }

    [Fact]
    public void Soul_Burn_takes_no_other_mana_for_X()
    {
        var game = Start(new Do("P1"));
        As(game, Held(game, "Soul Burn"), "{2}{G}{G}{U}{B}", left: 3);
        Shows(game, "life 20; their life 20; Soul Burn grave");
    }

    [Fact]
    public void Semesters_End_brings_them_back_stronger_at_the_next_end_step()
    {
        var game = Start(new Do("Mine|Lent|Jace Beleren"));
        Lay(game, "Mine 2/2, Jace Beleren, their Foe 2/2, their Lent 2/2, Rock is Artifact");
        Give(game, Id(game, "Lent"), P0);
        Play(game, "Semester's End", "{3}{W}");
        Assert.Equal("Jace Beleren,Lent,Mine", Offer(game));
        Shows(game, "Mine exile; Lent exile; Jace Beleren exile; Foe field");
        Go(game, Step.End);
        Shows(game, "Mine 3/3; Mine x1; Mine mine; Lent x1; Lent theirs; Jace Beleren loyalty=4; Jace Beleren +1/+1=0");
    }

    [Theory]
    [InlineData("Mine|Foe|Other", "1", "Mine x1; Foe x1; Other x1", "Mine x0; Foe x0; Other x0")]
    [InlineData("Mine", "3", "Mine x3; Foe x0; Other x0", "Mine x0; Foe x0; Other x0")]
    public void Bounty_of_the_Hunt_lends_three_counters_until_cleanup(string targets, string each, string now, string later)
    {
        var game = Start(new Do(targets, few: true));
        Lay(game, "Mine 2/2, their Foe 2/2, Other 2/2, grown Grown 2/2");
        Say(game, "how many", each);
        Play(game, "Bounty of the Hunt", "{3}{G}{G}");
        Shows(game, now + "; Grown x1");
        Go(game, Step.End);
        Shows(game, now + "; Grown x1");
        Go(game, Step.Cleanup);
        Shows(game, later + "; Grown x1");
    }

    [Fact]
    public void Bounty_of_the_Hunt_may_cost_a_green_card()
    {
        var game = Start(new Do("Leaf|Mine", few: true));
        Lay(game, "Mine 2/2, hand Blue 1/1 blue");
        var it = Held(game, "Bounty of the Hunt");
        Assert.False(For(game, it, ""));
        var leaf = Held(game, Card("Leaf 1/1"));
        As(game, it, "");
        Assert.Equal(("Exile,Graveyard", 3), (Zones(game, leaf, it), Counters(game, Id(game, "Mine"))));
        Shows(game, "Blue hand");
    }

    [Theory]
    [InlineData("{1}{R}", 1, 20)]
    [InlineData("{2}{R}{R}", 2, 20)]
    [InlineData("{2}{R}{G}", 2, 21)]
    [InlineData("{4}{R}{R}{G}{G}", 4, 22)]
    public void Primitive_Justice_destroys_an_artifact_more_for_each_payment(string mana, int count, int life)
    {
        var game = Start();
        Lay(game, "their Rock is Artifact, their Stone is Artifact, their Idol is Artifact, their Urn is Artifact, their Vase is Artifact, their Charm is Enchantment");
        As(game, "Primitive Justice", mana);
        Assert.Equal((count, life, 5 - count), (Buried(game, P1), Life(game), game.State.Battlefield.Count(x => x.Card.Types.Contains("Artifact"))));
        Shows(game, "Charm field");
    }

    [Fact]
    public void Become_Anonymous_hides_a_creature_among_the_top_cards()
    {
        var game = Start(new Do("Serra Angel"));
        var angel = Lay(game, "Serra Angel, their Foe 2/2, Lent 2/2")[0];
        Give(game, Id(game, "Lent"), P1);
        var token = Put(game, Body("Copy") with { IsToken = true }, P0);
        var pile = Pile(game, "Ox 3/3, Shock, Under 1/1");
        Play(game, "Become Anonymous", "{2}{U}{U}");
        Assert.Equal("Lent,Serra Angel", Offer(game));
        ObjectId[] all = [angel, pile[0], pile[1]];
        Assert.All(all, x => Assert.Equal(("2/2 Colorless Creature", true, true, P0), (Looks(game, x), game.State.Object(x).FaceDown, Tapped(game, x), game.State.Object(x).Controller)));
        Shows(game, "Under top");
        Pool(game, "{3}{W}{W}");
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<TurnFaceUp>(), x => x.Permanent == pile[1]);
        Unmask(game, angel, "{3}{W}{W}");
        Assert.Equal("4/4 White Creature Angel", Looks(game, angel));
    }

    [Theory]
    [InlineData("", "Serra Angel field; Serra Angel d0")]
    [InlineData("{2}", "Serra Angel field; Serra Angel d2")]
    public void Become_Anonymous_gives_them_ward(string mana, string after)
    {
        var game = Start(new Do("Serra Angel"), new Do("Serra Angel"));
        var angel = Lay(game, "Serra Angel")[0];
        Play(game, "Become Anonymous", "{2}{U}{U}");
        game.Emit(new CountersChanged(angel, "+1/+1", 1));
        As(game, Held(game, "Shock", P1), mana + "{R}", by: P1, left: mana == "" ? 0 : 2, settle: false);
        Settle(game);
        Shows(game, after);
    }

    [Fact]
    public void Ertais_Meddling_delays_a_spell()
    {
        var game = Start(new Do("Shock"), new Do("P0"));
        Assert.False(Playable(game, Held(game, "Ertai's Meddling"), "{U}"));
        var shock = As(game, "Shock", "{R}", by: P1, settle: false);
        Assert.False(Playable(game, Held(game, "Ertai's Meddling"), "{U}"));
        As(game, "Ertai's Meddling", "{2}{U}");
        Shows(game, "Shock exile; Shock delay=2; life 20");
        Turn(game, P0, Step.Upkeep);
        Shows(game, "Shock delay=2");
        Turn(game, P1, Step.Upkeep);
        Shows(game, "Shock delay=1; life 20");
        Turn(game, P0);
        Turn(game, P1, Step.Upkeep);
        Shows(game, "life 18");
        Assert.NotEqual(Zone.Exile, In(game, shock));
        Turn(game, P0);
        Turn(game, P1, Step.Upkeep);
        Shows(game, "life 18");
    }

    [Theory]
    [InlineData("Forest", 3, 3)]
    [InlineData("no", 1, 2)]
    public void Wave_of_Vitriol_trades_nonbasic_lands_for_basic_ones(string pick, int forests, int plains)
    {
        var game = Start();
        Lay(game, "tapped Forest, tapped Sanctum of Ugin, tapped Urza's Mine, Rock is Artifact, Mine 2/2, their Charm is Enchantment, their Wasteland, 2 their Plains, their Foe 2/2");
        Say(game, "", pick);
        Say(game, "", pick == "no" ? "no" : "Plains", P1);
        Play(game, "Wave of Vitriol", "{5}{G}{G}");
        Shows(game, "Sanctum of Ugin grave; Urza's Mine grave; Rock grave; Charm grave; Wasteland grave; Mine field; Foe field");
        Assert.Equal((forests, plains), (On(game, "Forest"), On(game, "Plains", P1)));
        Assert.Equal((forests, plains - 2), (game.State.Battlefield.Count(x => x.Tapped && x.Controller == P0), game.State.Battlefield.Count(x => x.Tapped && x.Controller == P1)));
    }

    [Fact]
    public void Valgavoths_Onslaught_manifests_dread_X_times_with_X_counters()
    {
        var game = Start();
        Pile(game, "A 1/1, B 1/1, C 1/1, D 1/1, E 1/1");
        Say(game, "", "A>C");
        As(game, "Valgavoth's Onslaught", "{4}{G}");
        Shows(game, "A field; B grave; C field; D grave; E top; A x2; C x2; A 4/4; C 4/4");
        Assert.True(game.State.Object(Id(game, "A")).FaceDown);
        Shows(game, "Valgavoth's Onslaught grave");
    }

    [Fact]
    public void Terminal_Velocity_throws_in_a_creature_that_bursts()
    {
        var game = Start(new Do("Ox"));
        Lay(game, "hand Ox 2/2 {3}, hand Rock is Artifact {5}, hand Charm is Enchantment, Mine 4/4, their Foe 3/3");
        Play(game, "Terminal Velocity", "{4}{R}{R}");
        Assert.Equal("Ox,Rock", Offer(game));
        Shows(game, "Ox field; Ox +Haste; Rock hand; Mine d0");
        Go(game, Step.End);
        Shows(game, "Ox grave; Mine d3; Foe grave; life 20");
    }

    [Theory]
    [InlineData("Rock", "Rock exile; Mine d5; Foe grave")]
    [InlineData("no", "Rock hand; Mine d0; Foe field")]
    public void Terminal_Velocity_bursts_however_it_leaves(string pick, string after)
    {
        var game = Start();
        Lay(game, "hand Rock is Artifact {5}, Mine 9/9, their Foe 3/3");
        Say(game, "", pick);
        Play(game, "Terminal Velocity", "{4}{R}{R}");
        if (pick != "no")
        {
            Turn(game, P1, Step.End);
            Shows(game, "Rock field; Rock +Haste");
            game.MoveToZone(Id(game, "Rock"), Zone.Exile);
            Settle(game);
        }
        Shows(game, after);
    }

    [Theory]
    [InlineData("{3}", "Ox field", 0)]
    [InlineData("{2}", "Ox grave", 2)]
    public void Swallowed_by_Leviathan_surveils_before_it_counts(string mana, string after, int left)
    {
        var game = Start(new Do("Ox"));
        Lay(game, "grave Forest");
        Pile(game, "A 1/1, B 1/1, C 1/1");
        Say(game, "surveil", "A|B");
        Turn(game, P1);
        As(game, Card("Ox 2/2"), "{1}{G}", by: P1, settle: false);
        Play(game, "Swallowed by Leviathan", "{2}{U}", settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Shows(game, "A grave; B grave; C top; " + after);
        Assert.Equal(left, game.State.Player(P1).Pool.Total);
    }

    [Theory]
    [InlineData("2", "5", "9:15")]
    [InlineData("4", "1", "16:9")]
    [InlineData("3", "3", "8:8")]
    public void Goblin_Game_costs_what_was_hidden_and_half_the_rest(string mine, string theirs, string lives)
    {
        var game = Start();
        Say(game, "", mine);
        Say(game, "", theirs, P1);
        Play(game, "Goblin Game", "{5}{R}{R}");
        Assert.Equal(lives, Lives(game));
        Assert.Equal(1, Of(game).Asked.OfType<ChooseNumber>().Single().Min);
    }

    [Theory]
    [InlineData("{1}{G}")]
    [InlineData("{1}{U}")]
    public void Flotsam_mills_three_and_investigates(string mana)
    {
        var game = Start();
        var it = Held(game, "Flotsam // Jetsam");
        Assert.False(For(game, it, "{2}"));
        As(game, it, mana);
        Assert.Equal((4, "Colorless Artifact Clue"), (Buried(game), Made(game)));
        Pay(game, Tokens(game).Single().Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Ox", "Ox field; Ox mine; Shock grave; their life 20")]
    [InlineData("Shock|P1", "Ox grave; Shock exile; their life 18")]
    [InlineData("no", "Ox grave; Shock grave; their life 20")]
    public void Jetsam_casts_a_spell_from_their_graveyard(string pick, string after)
    {
        var game = Start();
        Pile(game, "Ox 2/2, Forest, Shock", P1);
        Grave(game, "Opt");
        var it = Held(game, "Flotsam // Jetsam");
        Say(game, "", pick);
        Back(game, it, "{4}{U}{B}");
        if (pick != "no") Assert.Equal("Ox,Shock", Of(game).Offers[0].Names);
        Shows(game, after);
        Assert.Equal(pick == "no" ? 3 : 2, Buried(game, P1));
    }

    [Theory]
    [InlineData("Shock|P1", "Shock exile; Ox grave; their life 18")]
    [InlineData("no", "Shock grave; Ox grave; their life 20")]
    public void Sorcerous_Squall_delves_and_casts_one_of_nine(string pick, string after)
    {
        var game = Start();
        Lay(game, "5 grave Forest");
        Pile(game, "Ox 2/2, Shock", P1);
        var it = Held(game, "Sorcerous Squall");
        Assert.False(For(game, it, "{U}{U}{U}"));
        Say(game, "", "P1");
        As(game, it, "{1}{U}{U}{U}", settle: false);
        Assert.Equal((0, 5), (Buried(game), game.P0().Exile.Count));
        Say(game, "", pick);
        Settle(game);
        Shows(game, after);
        Assert.Equal(pick == "no" ? 9 : 8, Buried(game, P1));
    }

    [Theory]
    [InlineData("2", "Foe stun=1; Other stun=1; Foe tapped; Other tapped", 1)]
    [InlineData("1", "Foe stun=1; Other stun=0; Other tapped", 2)]
    [InlineData("0", "Foe stun=0; Other stun=0; Other tapped", 3)]
    public void Suppression_Ray_taps_and_stuns_for_energy(string pays, string after, int left)
    {
        var game = Start();
        Lay(game, "their Foe 2/2, their Other 2/2, tapped their Idle 2/2, Mine 2/2");
        Charge(game, 3);
        Say(game, "", "P1>" + (pays == "0" ? "no" : pays == "1" ? "Foe" : "Foe|Other"));
        Say(game, "pay", pays);
        As(game, "Suppression Ray // Orderly Plaza", "{3}{W}{U}");
        Shows(game, after + "; Idle stun=0; Mine untapped");
        Assert.Equal(left, Energy(game));
        if (pays != "0") Assert.Equal("Foe,Other", Offer(game));
        Turn(game, P1, Step.Untap);
        if (pays == "1") Shows(game, "Foe tapped; Foe stun=0; Other untapped");
    }

    [Theory]
    [InlineData("Suppression Ray // Orderly Plaza", "UW")]
    [InlineData("Bloodsoaked Insight // Sanguine Morass", "BR")]
    public void Orderly_Plaza_and_Sanguine_Morass_enter_tapped(string card, string taps)
    {
        var game = Start();
        var it = Held(game, card);
        PlayBack(game, it);
        Assert.Equal((true, "Colorless Land", taps), (Tapped(game, it), Looks(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData(0, "{5}{B}{R}")]
    [InlineData(3, "{2}{B}{R}")]
    [InlineData(9, "{R}{R}")]
    public void Bloodsoaked_Insight_costs_less_for_the_life_they_lost(int lost, string mana)
    {
        var game = Start();
        game.ChangeLife(P1, -lost, "test");
        game.ChangeLife(P1, 5, "test");
        game.ChangeLife(P0, -2, "test");
        Pile(game, "Ox 2/2 blue, Elk 2/2 white, Wasteland, Under 1/1", P1);
        var it = Held(game, "Bloodsoaked Insight // Sanguine Morass");
        foreach (var less in TooLittle(mana)) Assert.False(For(game, it, less, null) && game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it && x.Alternative == -1), less);
        As(game, it, mana);
        Shows(game, "Ox exile; Elk exile; Wasteland exile");
        Assert.Equal("Under", Tops(game, 1, P1));
        As(game, Id(game, "Ox"), "{G}{R}");
        Land(game, Id(game, "Wasteland"));
        Shows(game, "Ox mine; Wasteland mine");
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(Playable(game, Id(game, "Elk"), "{B}{B}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, Id(game, "Elk"), "{W}{W}"));
    }

    [Theory]
    [InlineData("", "Foe d2; tokens 1")]
    [InlineData("grown Host 1/1 Army", "Foe d4; Host x3; Host 4/4; tokens 0")]
    public void Foray_of_Orcs_hits_one_of_theirs_with_the_Armys_power(string army, string after)
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 1/9, their Other 1/9, Mine 1/9" + (army == "" ? "" : ", " + army));
        Play(game, "Foray of Orcs", "{3}{R}");
        Assert.Equal("Foe,Other", Offer(game));
        Shows(game, after + "; Other d0");
        Assert.Contains("Army", army == "" ? Made(game) : Looks(game, Id(game, "Host")));
        Assert.Contains("Orc", army == "" ? Made(game) : Looks(game, Id(game, "Host")));
    }

    [Fact]
    public void Wayta_Trainer_Prodigy_has_a_creature_fight_one_of_theirs()
    {
        var game = Start();
        var it = Play(game, "Wayta, Trainer Prodigy", "{R}{G}{W}");
        Assert.Equal("1/5 Haste", Is(game, it));
        Lay(game, "Mine 2/4, their Foe 3/3");
        Say(game, "", "Mine>Foe");
        Pool(game, "{2}{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal((0, true), (game.P0().Pool.Total, Tapped(game, it)));
        Settle(game);
        Shows(game, "Mine d3; Foe d2; Wayta, Trainer Prodigy d0");
    }

    [Theory]
    [InlineData("Mine>Other", "{G}", "Mine d1; Other d2; Foe d0")]
    [InlineData("Mine>Foe", "{2}{G}", "Mine d3; Other d0; Foe d2")]
    public void Wayta_Trainer_Prodigy_trains_two_of_your_own_for_less(string targets, string spent, string after)
    {
        var game = Start();
        var it = Enter(game, "Wayta, Trainer Prodigy");
        Lay(game, "Mine 2/4, Other 1/4, their Foe 3/3");
        Say(game, "", targets);
        Pool(game, "{2}{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(spent == "{G}" ? 2 : 0, game.P0().Pool.Total);
        Shows(game, after);
    }

    [Fact]
    public void Wayta_Trainer_Prodigy_cannot_fight_theirs_for_one_mana()
    {
        var game = Start();
        var it = Enter(game, "Wayta, Trainer Prodigy");
        Lay(game, "their Foe 3/3");
        Assert.False(Offered(game, it, "{G}"));
        Lay(game, "Mine 2/4");
        Say(game, "", "Mine>Foe>Wayta, Trainer Prodigy");
        Pool(game, "{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Shows(game, "Foe d0");
    }

    [Fact]
    public void Wayta_Trainer_Prodigy_doubles_what_damage_to_your_creatures_triggers()
    {
        var game = Start();
        var it = Enter(game, "Wayta, Trainer Prodigy");
        Lay(game, "Ripjaw Raptor, their Ripjaw Raptor, Thieving Magpie, their Foe 1/1, Doomed Traveler");
        var (mine, theirs) = (game.State.Battlefield.First(x => x.Card.Name == "Ripjaw Raptor" && x.Controller == P0).Id, game.State.Battlefield.First(x => x.Card.Name == "Ripjaw Raptor" && x.Controller == P1).Id);
        Hit(game, it, mine, 1);
        Hit(game, it, theirs, 1);
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
        // Damage to a player, and what the damage leads to, aren't it.
        Hit(game, Id(game, "Thieving Magpie"), P1, 1);
        Hit(game, it, Id(game, "Doomed Traveler"), 1);
        Assert.Equal((3, 1), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Echoes_of_Eternity_copies_colorless_spells_and_doubles_colorless_triggers()
    {
        var game = Start();
        var it = Held(game, "Echoes of Eternity");
        Assert.False(For(game, it, "{2}{W}{W}{W}{W}"));
        As(game, it, "{6}");
        Assert.Equal("Colorless Enchantment Kindred Eldrazi", Looks(game, it));
        As(game, Card("Golem 1/1 colorless"), "{2}");
        As(game, Card("Ox 1/1"), "{1}{G}");
        Assert.Equal((2, 1), (On(game, "Golem"), On(game, "Ox")));
        Assert.Equal("1/1 Colorless Creature Bear", Made(game));
        // A colored permanent's trigger comes once.
        As(game, "Wall of Omens", "{1}{W}");
        Assert.Equal(1, Hand(game));
        // The spell and its copy each enter and trigger twice.
        As(game, "Solemn Simulacrum", "{4}");
        Assert.Equal(4, On(game, "Forest"));
    }

    [Fact]
    public void Echoes_of_Eternity_doubles_a_colorless_spells_own_trigger_but_not_theirs()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Enter(game, "Echoes of Eternity");
        // Cast triggers of the spell itself: two cards each time.
        As(game, "Elder Deep-Fiend", "{8}", settle: false);
        Settle(game);
        Lay(game, "their Solemn Simulacrum");
        Assert.Equal(1, On(game, "Plains", P1));
        As(game, Card("Golem 1/1 colorless"), "{2}", by: null);
        Assert.Equal(2, On(game, "Golem"));
        Turn(game, P1);
        As(game, Card("Rival 1/1 colorless"), "{2}", by: P1);
        Assert.Equal(1, On(game, "Rival", P1));
    }

    [Fact]
    public void Minas_Morgul_Dark_Fortress_makes_a_shadowy_Wraith()
    {
        var game = Start(new Do("Mine"));
        var it = PlayLand(game, "Minas Morgul, Dark Fortress");
        Assert.Equal((true, "B"), (Tapped(game, it), TapsFor(game, it)));
        var ids = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{B}{T}");
        Assert.Equal(("2/2 Green Creature Bear Wraith", true, 1), (Looks(game, ids[0]), Has(game, ids[0], "Shadow"), Counters(game, ids[0], "shadow")));
        Declare(game, ids[0], ids[1]);
        Assert.Equal("Foe", Blocks(game, (ids[2], ids[1])));
        game.Emit(new CombatEnded());
        Declare(game, ids[0], ids[1]);
        Assert.Equal("", Blocks(game, (ids[2], ids[0])));
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal("2/2 Green Creature Bear Wraith", Looks(game, ids[0]));
        Count(game, ids[0], "shadow", -1);
        Assert.Equal(("2/2 Green Creature Bear", false), (Looks(game, ids[0]), Has(game, ids[0], "Shadow")));
    }

    [Fact]
    public void Illusionary_Terrain_turns_one_basic_land_type_into_another()
    {
        var game = Start();
        Say(game, "", "Forest>Mountain");
        var it = Play(game, "Illusionary Terrain", "{U}{U}");
        Hush(game);
        var ids = Lay(game, "Forest, their Forest, Snow-Covered Forest, Taiga, Plains, Mountain");
        Assert.Equal("R,R,R,GR,W,R", string.Join(",", ids.Select(x => TapsFor(game, x))));
        Assert.Equal("Colorless Land Mountain", Looks(game, ids[0]));
        foreach (var id in ids) game.Emit(new Tapped(id));
        Pool(game, "");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Pool(game, "{2}");
        Settle(game);
        Assert.Equal((1, 0, Zone.Battlefield), (Counters(game, it, "age"), game.P0().Pool.Total, In(game, it)));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Pool(game, "{3}");
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal("G", TapsFor(game, ids[0]));
    }

    [Fact]
    public void Hazoret_Godseeker_fights_only_at_max_speed()
    {
        var game = Start(new Do("Small"));
        var it = Play(game, "Hazoret, Godseeker", "{1}{R}");
        Assert.Equal(("5/3 Haste,Indestructible,StartYourEngines", 1), (Is(game, it), game.P0().Speed));
        var ids = Lay(game, "Small 2/2, Big 3/3, their Foe 9/9");
        Assert.Equal("Small", Declare(game, it, ids[0]));
        Strike(game);
        Assert.Equal(2, game.P0().Speed);
        game.Emit(new Untapped(ids[0]));
        Pay(game, it, "{1}{T}");
        Assert.Equal("Hazoret, Godseeker,Small".Split(',')[^1], Offer(game).Split(',')[^1]);
        Assert.DoesNotContain("Big", Offer(game));
        Declare(game, ids[0], ids[1]);
        Assert.Equal("", Blocks(game, (ids[2], ids[0])));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Declare(game, ids[2]);
        Assert.Equal("", Blocks(game, (it, ids[2])));
        game.Emit(new SpeedChanged(P0, 4, game.State.Turn));
        Turn(game, P1);
        game.Emit(new Untapped(ids[2]));
        Declare(game, ids[2]);
        Assert.Equal("Hazoret, Godseeker", Blocks(game, (it, ids[2])));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Assert.Equal("Hazoret, Godseeker", Declare(game, it));
    }

    [Theory]
    [InlineData("3/3", "")]
    [InlineData("4/4", "Foe")]
    public void Thieves_Tools_let_a_weak_creature_past(string size, string blocking)
    {
        var game = Start();
        var it = Play(game, "Thieves' Tools", "{1}{B}");
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        game.MoveToZone(Tokens(game).Single().Id, Zone.Graveyard);
        var ids = Lay(game, $"Mine {size}, their Foe 2/2");
        Pay(game, it, "{2}");
        Assert.Equal(ids[0], On(game, it));
        Declare(game, ids[0]);
        Assert.Equal(blocking, Blocks(game, (ids[1], ids[0])));
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "Foe")]
    public void Gutter_Skulker_cannot_be_blocked_when_it_attacks_alone(bool alone, string blocking)
    {
        var game = Start();
        var it = Play(game, "Gutter Skulker // Gutter Shortcut", "{3}{U}");
        Assert.Equal("3/3", PT(game, it));
        var ids = Lay(game, "Mine 2/2, their Foe 2/2");
        Declare(game, alone ? [it] : [it, ids[0]]);
        Assert.Equal(blocking, Blocks(game, (ids[1], it)));
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "Foe")]
    public void Gutter_Shortcut_lets_the_enchanted_creature_slip_by_alone(bool alone, string blocking)
    {
        var game = Start(new Do("Mine"));
        var ids = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        var it = Grave(game, "Gutter Skulker // Gutter Shortcut");
        foreach (var less in TooLittle("{3}{U}")) Assert.False(For(game, it, less, "with disturb"));
        As(game, it, "{3}{U}", "with disturb");
        Assert.Equal(("Blue Enchantment Aura", ids[0]), (Looks(game, it), On(game, it)));
        Declare(game, alone ? [ids[0]] : [ids[0], ids[1]]);
        Assert.Equal(blocking, Blocks(game, (ids[2], ids[0])));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Hithlain_Rope_finds_a_land_and_goes_to_the_opponent_and_back()
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Hithlain Rope", "{2}");
        Pay(game, it, "{1}{T}", "search");
        Assert.Equal((1, true, P1), (On(game, "Forest"), game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped, game.State.Object(it).Controller));
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Pay(game, it, "{2}{T}", "draw", by: P1);
        Assert.Equal((1, 0, P0), (Hand(game, P1), Hand(game), game.State.Object(it).Controller));
    }

    [Fact]
    public void Hithlain_Rope_cannot_be_sacrificed()
    {
        var game = Start();
        Enter(game, "Hithlain Rope");
        var atog = Enter(game, "Atog");
        Assert.False(Offered(game, atog));
        Lay(game, "Rock is Artifact");
        Assert.True(Offered(game, atog));
        As(game, "Diabolic Edict", "{1}{B}");
        Shows(game, "Hithlain Rope field");
        game.Sacrifice(P0, Id(game, "Hithlain Rope"));
        Shows(game, "Hithlain Rope field");
    }

    [Fact]
    public void Opposition_Agent_finds_for_the_opponent_and_keeps_it()
    {
        var game = Start(new Do("Ox"), new Do("Elk"));
        var it = Held(game, "Opposition Agent");
        Turn(game, P1);
        As(game, it, "{2}{B}");
        Assert.Equal("3/2", PT(game, it));
        foreach (var card in new[] { "Ox 1/1 white", "Elk 9/9", "Shock" }) Put(game, Card(card), P1, Zone.Library);
        As(game, "Demonic Tutor", "{1}{B}", by: P1);
        Shows(game, "Ox exile; Elk library; their hand 0");
        Turn(game, P0);
        Dies(game, it);
        As(game, Id(game, "Ox"), "{B}{B}");
        Shows(game, "Ox mine; Ox field");
    }

    [Fact]
    public void Opposition_Agent_takes_the_land_they_fetch_and_leaves_your_search_alone()
    {
        var game = Start(new Do("Ox"));
        Enter(game, "Opposition Agent");
        Put(game, Card("Ox 1/1"), P0, Zone.Library);
        As(game, "Demonic Tutor", "{1}{B}");
        Shows(game, "Ox hand");
        Turn(game, P1);
        Say(game, "", "Plains");
        As(game, "Rampant Growth", "{1}{G}", by: P1);
        Assert.Equal((0, "Plains"), (On(game, "Plains", P1), ExileOf(game, P1)));
        Turn(game, P0);
        Land(game, game.State.Player(P1).Exile.Single());
        Assert.Equal(1, On(game, "Plains"));
    }

    [Theory]
    [InlineData("{W}{W}", "field")]
    [InlineData("{W}{U}", "grave")]
    public void Drought_costs_two_white_in_your_upkeep(string mana, string after)
    {
        var game = Start();
        Play(game, "Drought", "{2}{W}{W}");
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Pool(game, mana);
        Settle(game);
        Shows(game, "Drought " + after);
    }

    [Fact]
    public void Drought_asks_a_Swamp_for_each_black_mana_symbol()
    {
        var game = Start(new Do(), new Do("Swamp"));
        Enter(game, "Drought");
        Turn(game, P1);
        Lay(game, "3 tapped their Swamp, their Plains, their Pestilence, tapped Swamp, tapped their Forest");
        var knight = Held(game, Creature("Knight", cost: "{1}{B}{B}"), P1);
        As(game, knight, "{1}{B}{B}", by: P1);
        Assert.Equal((1, 1, 2), (On(game, "Swamp", P1), On(game, "Swamp"), Buried(game, P1)));
        Assert.False(For(game, Held(game, Creature("Second", cost: "{1}{B}{B}"), P1), "{1}{B}{B}", by: P1));
        As(game, Card("Ox 1/1"), "{1}{G}", by: P1);
        Assert.Equal(1, On(game, "Swamp", P1));
        Pay(game, Id(game, "Pestilence"), "{B}", by: P1);
        Assert.Equal((0, 19), (On(game, "Swamp", P1), Life(game)));
        Assert.False(Offered(game, Id(game, "Pestilence"), "{B}", by: P1));
        // Half black is black, whatever pays for it.
        Assert.False(For(game, Held(game, Creature("Mongrel", cost: "{B/G}"), P1), "{G}", by: P1));
    }

    [Fact]
    public void Morophon_the_Boundless_takes_one_mana_of_each_color_off()
    {
        var game = Start();
        Say(game, "", "Goblin");
        var it = Play(game, "Morophon, the Boundless", "{7}");
        Hush(game);
        Lay(game, "Gob 2/2 Goblin, Cat 2/2 Cat, their Foe 2/2 Goblin");
        Assert.Equal("6/6", PT(game, it));
        Shows(game, "Gob 3/3; Cat 2/2; Foe 2/2; Morophon, the Boundless +Changeling");
        void Costs(CardDefinition card, string mana)
        {
            var id = Held(game, card);
            foreach (var less in TooLittle(mana)) Assert.False(Castable(game, id, less), $"{card.Name} for {less}");
            Assert.True(Castable(game, id, mana), card.Name);
        }
        Costs(Creature("One", type: "Goblin", cost: "{1}{G}"), "{1}");
        Costs(Creature("Two", type: "Goblin", cost: "{4}{R}{W}{W}"), "{4}{W}");
        Costs(Creature("Three", type: "Goblin", cost: "{W}{U}{B}{R}{G}"), "");
        Costs(Creature("Lion", type: "Cat", cost: "{1}{G}"), "{1}{G}");
    }

    [Theory]
    [InlineData(0, "{5}{R}")]
    [InlineData(1, "{4}{R}")]
    [InlineData(2, "{4}{R}")]
    public void Gnoll_War_Band_costs_less_if_the_opponent_was_hit(int hits, string mana)
    {
        var game = Start();
        var mine = Mine(game);
        Hit(game, mine, P0, 1);
        game.ChangeLife(P1, -3, "test");
        for (var i = 0; i < hits; i++) Hit(game, mine, P1, 1);
        var it = Play(game, "Gnoll War Band", mana);
        Assert.Equal("5/5 Menace", Is(game, it));
        Declare(game, it);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Sailors_Bane_costs_less_for_instants_sorceries_and_adventures_gone()
    {
        var game = Start(null, new Do("Sailors' Bane"));
        Lay(game, "grave Shock, grave Divination, exiled Opt, grave Ox 2/2, grave Forest, their grave Opt, their exiled Shock");
        Grave(game, "Bonecrusher Giant // Stomp");
        Put(game, "Bonecrusher Giant // Stomp", P0, Zone.Exile);
        var it = Play(game, "Sailors' Bane", "{2}{U}{U}");
        Assert.Equal("7/7", PT(game, it));
        As(game, Held(game, "Shock", P1), "{R}{R}{R}{R}", by: P1, left: 3);
        Assert.Equal(0, Damage(game, it));
        As(game, Held(game, "Shock", P1), "{R}{R}{R}{R}{R}", by: P1, left: 4, settle: false);
        Settle(game);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Merseine_holds_a_creature_until_its_controller_pays_its_cost_three_times()
    {
        var game = Start(new Do("Foe"));
        var foe = Lay(game, "tapped their Foe 2/2")[0];
        var it = Play(game, "Merseine", "{2}{U}{U}");
        Assert.Equal((foe, 3), (On(game, it), Counters(game, it, "net")));
        Assert.False(Offered(game, it, "{1}{G}"));
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        for (var i = 2; i >= 0; i--)
        {
            Pay(game, it, "{1}{G}", by: P1);
            Assert.Equal(i, Counters(game, it, "net"));
        }
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, foe));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Bello_Bard_of_the_Brambles_wakes_artifacts_and_enchantments_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Bello, Bard of the Brambles", "{1}{R}{G}");
        var ids = Lay(game, "Rock is Artifact {4}, Charm is Enchantment {5}, Pebble is Artifact {3}, their Stone is Artifact {4}");
        var (sword, aura) = (Put(game, Of("Sword", "Artifact", "Equipment", "{4}"), P0), Put(game, Of("Veil", "Enchantment", "Aura", "{4}"), P0));
        game.Emit(new Attached(aura, it));
        Settle(game);
        Assert.Equal("4/4 Colorless Artifact Creature Elemental", Looks(game, ids[0]));
        Assert.Equal("4/4 Colorless Creature Enchantment Elemental", Looks(game, ids[1]));
        Assert.Equal("4/4 Haste,Indestructible", Is(game, ids[0]));
        Assert.Equal("Colorless Artifact,Colorless Artifact,Colorless Artifact Equipment,Colorless Enchantment Aura", string.Join(",", new[] { ids[2], ids[3], sword, aura }.Select(x => Looks(game, x))));
        Fight(game, [ids[0]]);
        Assert.Equal((16, 1, 0), (Life(game, P1), Hand(game), Hand(game, P1)));
        Turn(game, P1);
        Assert.Equal(("Colorless Artifact", false), (Looks(game, ids[0]), Has(game, ids[0], "Indestructible")));
    }

    [Fact]
    public void Cursed_Wombat_adds_a_counter_once_a_turn_to_each_of_yours()
    {
        var game = Start();
        var it = Play(game, "Cursed Wombat", "{B}{G}");
        var ids = Lay(game, "Mine 2/2, Rock is Artifact, their Foe 2/2");
        Assert.Equal("2/3", PT(game, it));
        Pay(game, it, "{2}{B}{G}");
        Assert.Equal(3, Counters(game, it));
        Pay(game, it, "{2}{B}{G}");
        Assert.Equal(3, Counters(game, it));
        foreach (var id in ids) Count(game, id, "+1/+1", 1);
        Assert.Equal("2,2,1", Counted(game, "+1/+1", ids));
        foreach (var id in ids) Count(game, id, "+1/+1", 1);
        Assert.Equal("3,3,2", Counted(game, "+1/+1", ids));
        Count(game, ids[0], "charge", 1);
        Turn(game, P1);
        Count(game, ids[0], "-1/-1", 1);
        foreach (var id in ids) Count(game, id, "+1/+1", 1);
        Assert.Equal(5, Counters(game, ids[1]));
        Assert.Equal(3, Counters(game, ids[2]));
    }

    [Fact]
    public void Tyvar_the_Bellicose_makes_attacking_Elves_deadly()
    {
        var game = Start();
        var it = Play(game, "Tyvar the Bellicose", "{2}{B}{G}");
        var ids = Lay(game, "Elf 1/1 Elf, Idle 1/1 Elf, Mine 2/2");
        Assert.Equal("5/4", Is(game, it));
        Declare(game, ids[0], ids[2]);
        Assert.Equal("True,False,False,False", string.Join(",", new[] { ids[0], ids[1], ids[2], it }.Select(x => Has(game, x, "Deathtouch"))));
        Turn(game, P1);
        Assert.False(Has(game, ids[0], "Deathtouch"));
    }

    [Fact]
    public void Tyvar_the_Bellicose_grows_creatures_by_the_mana_they_make()
    {
        var game = Start();
        Enter(game, "Tyvar the Bellicose");
        var ids = Lay(game, "Llanowar Elves, Palladium Myr, their Llanowar Elves, Mind Stone");
        void Tap(ObjectId id)
        {
            var who = game.State.Object(id).Controller;
            game.Emit(new Untapped(id));
            game.TapsForManaByHand = [who];
            game.Emit(new PriorityGiven(who));
            game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == id), who);
            Settle(game);
        }
        foreach (var id in ids) Tap(id);
        Assert.Equal("1,2,0,0", Counted(game, "+1/+1", ids));
        Tap(ids[0]);
        Assert.Equal(1, Counters(game, ids[0]));
        Turn(game, P0);
        Tap(ids[0]);
        Assert.Equal(2, Counters(game, ids[0]));
    }

    [Fact]
    public void Tyvar_the_Bellicose_grows_an_Elf_that_pays_for_a_spell()
    {
        var game = Start();
        Enter(game, "Tyvar the Bellicose");
        var elf = Lay(game, "Llanowar Elves")[0];
        As(game, Creature("Ox", cost: "{G}"), "");
        Assert.Equal((true, 1), (Tapped(game, elf), Counters(game, elf)));
    }

    [Fact]
    public void Maralen_Fae_Ascendant_exiles_their_cards_and_casts_one_for_free()
    {
        var game = Start();
        Pile(game, "Ox 2/2 {1}, Elk 2/2 {3}, Hare 1/1 {1}, Forest, Under 1/1 {1}, Last 1/1 {1}", P1);
        var it = Play(game, "Maralen, Fae Ascendant", "{2}{B}{G}{U}");
        Assert.Equal(("4/5 Flying", "Elk,Ox"), (Is(game, it), ExileOf(game, P1)));
        Assert.Equal((true, false), (Playable(game, Id(game, "Ox")), Playable(game, Id(game, "Elk"))));
        Come(game, Card("Bear 2/2"));
        Assert.Equal(2, game.State.Player(P1).Exile.Count);
        Come(game, Card("Elf 1/1 Elf"));
        Come(game, Card("Faerie 1/1 Faerie"));
        Assert.Equal("Elk,Forest,Hare,Last,Ox,Under", ExileOf(game, P1));
        Assert.False(Playable(game, game.State.Player(P1).Exile.Single(x => game.State.Object(x).Card.Name == "Forest")));
        As(game, Id(game, "Elk"), "");
        Shows(game, "Elk mine; Elk field");
        Assert.False(Playable(game, Id(game, "Ox")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, Id(game, "Ox")));
    }

    [Fact]
    public void Theater_of_Horrors_opens_once_they_have_lost_life()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Theater of Horrors", "{1}{B}{R}");
        Pile(game, "Ox 2/2, Forest, Shock, Under 1/1");
        Put(game, Card("Other 1/1"), P0, Zone.Exile);
        for (var i = 0; i < 3; i++) Begin(game, Step.Upkeep);
        Begin(game, Step.Main1);
        var (ox, forest) = (Id(game, "Ox"), game.P0().Exile.Single(x => game.State.Object(x).Card.Name == "Forest"));
        Assert.Equal((false, false), (Playable(game, ox, "{1}{G}"), Playable(game, forest)));
        game.ChangeLife(P0, -1, "test");
        Assert.False(Playable(game, ox, "{1}{G}"));
        Pay(game, it, "{3}{R}");
        Assert.Equal(19, Life(game, P1));
        Assert.Equal((false, true, false), (Playable(game, ox, "{1}"), Playable(game, ox, "{1}{G}"), Playable(game, Id(game, "Other"), "{1}{G}")));
        Land(game, forest);
        As(game, ox, "{1}{G}");
        Shows(game, "Ox field; Under top");
        Turn(game, P1);
        game.ChangeLife(P1, -1, "test");
        Assert.False(Playable(game, Id(game, "Shock"), "{R}"));
        Turn(game, P0);
        Assert.False(Playable(game, Id(game, "Shock"), "{R}"));
        game.ChangeLife(P1, -1, "test");
        Assert.True(Playable(game, Id(game, "Shock"), "{R}"));
    }

    [Fact]
    public void Valgavoth_Terror_Eater_eats_what_would_go_to_their_graveyard()
    {
        var game = Start(new Do("Ox"), new Do("P0"));
        var it = Play(game, "Valgavoth, Terror Eater", "{6}{B}{B}{B}");
        Assert.Equal("9/9 Flying,Lifelink,Ward", Is(game, it));
        var ids = Lay(game, "their Ox 2/2 {3}, Mine 2/2, their Lent 2/2, their hand Elk 2/2, their hand Wasteland");
        Give(game, ids[2], P0);
        foreach (var id in new[] { ids[0], ids[1], ids[2] }) Dies(game, id);
        game.Discard(P1, ids[3]);
        game.Discard(P1, ids[4]);
        Settle(game);
        As(game, "Shock", "{R}", by: P1);
        Shows(game, "Ox exile; Mine grave; Lent grave; Elk exile; Wasteland exile; Shock exile; life 18");
        Pool(game, "{9}");
        As(game, ids[0], "");
        Shows(game, "Ox mine; Ox field; life 15");
        Land(game, ids[4]);
        Shows(game, "Wasteland mine; life 15");
        Turn(game, P1);
        Assert.False(Playable(game, Id(game, "Shock"), "{R}"));
        Turn(game, P0);
        Assert.True(Playable(game, Id(game, "Shock")));
        Dies(game, it);
        Assert.False(Playable(game, Id(game, "Shock"), "{R}"));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Valgavoth_Terror_Eater_is_warded_by_three_permanents(int count, bool done)
    {
        var game = Start(null, new Do("Valgavoth, Terror Eater"));
        var it = Enter(game, "Valgavoth, Terror Eater");
        Lay(game, $"{count} their Foe 2/2, 3 their tapped Plains");
        As(game, "Shock", "{R}", by: P1, settle: false);
        Settle(game, "Foe", P1);
        Assert.Equal((done ? 2 : 0, done ? 0 : 2, 3), (Damage(game, it), On(game, "Foe", P1), On(game, "Plains", P1)));
    }

    [Fact]
    public void Tinybones_Bauble_Burglar_stashes_what_they_discard()
    {
        var game = Start(null, new Do("Ox"));
        var it = Play(game, "Tinybones, Bauble Burglar", "{1}{B}");
        Assert.Equal("1/3", PT(game, it));
        var ids = Lay(game, "their hand Ox 2/2 white, their hand Wasteland, hand Mine 1/1");
        OnlyAsASorcery(game, it, "{3}{B}{T}");
        Pay(game, it, "{3}{B}{T}");
        Shows(game, "Ox exile; Ox stash=1; Mine hand; their hand 1");
        game.Discard(P1, ids[1]);
        game.Discard(P0, ids[2]);
        Settle(game);
        Shows(game, "Wasteland exile; Wasteland stash=1; Mine grave");
        Assert.Equal((false, true), (Playable(game, ids[0], "{B}"), Playable(game, ids[0], "{B}{B}")));
        Turn(game, P1);
        Assert.False(Playable(game, ids[0], "{B}{B}"));
        Turn(game, P0);
        Land(game, ids[1]);
        As(game, ids[0], "{B}{B}");
        Shows(game, "Ox mine; Ox stash=0; Wasteland mine");
        // Any Tinybones will do for the cards stashed.
        game.Discard(P1, Held(game, Card("Elk 1/1"), P1));
        Settle(game);
        Dies(game, it);
        Assert.False(Playable(game, Id(game, "Elk"), "{B}{B}"));
        Enter(game, "Tinybones, Bauble Burglar");
        Assert.True(Playable(game, Id(game, "Elk"), "{B}{B}"));
    }

    [Fact]
    public void Leonardo_Sewer_Samurai_recalls_the_small()
    {
        var game = Start();
        var it = Play(game, "Leonardo, Sewer Samurai", "{3}{W}");
        Assert.Equal("3/3 DoubleStrike,Sneak", Is(game, it));
        var ids = Lay(game, "grave Runt 1/4, grave Wall 4/1, grave Ox 2/2, grave Rock is Artifact, their grave Foe 1/1");
        Assert.Equal("True,True,False,False,False", string.Join(",", ids.Select(x => Playable(game, x, "{1}{G}"))));
        As(game, ids[0], "{1}{G}");
        Assert.Equal(1, Counters(game, ids[0], "finality"));
        Dies(game, ids[0]);
        Assert.Equal(Zone.Exile, In(game, ids[0]));
        Turn(game, P1);
        Assert.False(Playable(game, ids[1], "{1}{G}"));
    }

    [Fact]
    public void Leonardo_Sewer_Samurai_sneaks_in()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Held(game, "Leonardo, Sewer Samurai");
        Assert.False(For(game, it, "{2}{W}{W}", "with sneak"));
        Declare(game, mine);
        Blocks(game);
        Assert.False(For(game, it, "{4}", "with sneak"));
        As(game, it, "{2}{W}{W}", "with sneak");
        Assert.Equal((Zone.Hand, true, true), (In(game, mine), Tapped(game, it), game.State.Object(it).Attacking));
    }

    [Fact]
    public void Elsha_of_the_Infinite_casts_noncreatures_from_the_top_at_any_time()
    {
        var game = Start();
        var it = Play(game, "Elsha of the Infinite", "{2}{U}{R}{W}");
        Pile(game, "Trick is Sorcery, Rock is Artifact, Ox 2/2, Forest");
        Turn(game, P1, Step.Upkeep);
        As(game, Id(game, "Trick"), "{2}");
        Assert.Equal(("4/4", "Trick"), (PT(game, it), GraveOf(game)));
        As(game, Id(game, "Rock"), "{2}");
        Shows(game, "Rock field; Ox top");
        Turn(game, P0);
        Assert.Equal("3/3", PT(game, it));
        Assert.False(Playable(game, Id(game, "Ox"), "{1}{G}"));
        game.MoveToZone(Id(game, "Ox"), Zone.Graveyard);
        Assert.False(Playable(game, game.P0().Library[0]));
        // The flash is for the top card only.
        Turn(game, P1);
        Assert.False(Playable(game, Held(game, Trick()), "{1}"));
        Assert.DoesNotContain(game.P0().Library[0], HiddenInformation.Hidden(game.State, P0));
        Assert.Contains(game.P0().Library[1], HiddenInformation.Hidden(game.State, P0));
        Assert.Contains(game.P0().Library[0], HiddenInformation.Hidden(game.State, P1));
    }

    [Fact]
    public void Underworld_Breach_gives_escape_until_the_end_step()
    {
        var game = Start(new Do("P1|Ox"));
        Play(game, "Underworld Breach", "{1}{R}");
        var ids = Lay(game, "grave Shock, grave Forest, grave Ox 2/2");
        Assert.False(For(game, ids[0], "{R}", "with escape"));
        Lay(game, "grave Elk 2/2, their grave Opt");
        Assert.Equal((false, true, false, false), (For(game, ids[0], "", "with escape"), For(game, ids[0], "{R}", "with escape"), Playable(game, ids[1]), For(game, Id(game, "Opt"), "{U}", "with escape")));
        As(game, ids[0], "{R}", "with escape");
        Shows(game, "their life 18; Shock grave; Ox exile; Elk exile; Opt grave");
        Turn(game, P1, Step.End);
        Shows(game, "Underworld Breach grave");
        Lay(game, "4 grave Forest");
        Turn(game, P0);
        Assert.False(For(game, ids[0], "{R}", "with escape"));
    }

    [Fact]
    public void Solemn_Doomguide_lets_a_party_be_unearthed()
    {
        var game = Start();
        var it = Play(game, "Solemn Doomguide", "{3}{B}{B}");
        Assert.Equal("4/5 Flying", Is(game, it));
        var ids = Lay(game, "grave Cleric 2/2 Cleric, grave Rogue 2/2 Rogue, grave Warrior 2/2 Warrior, grave Wizard 2/2 Wizard, grave Ox 2/2, their grave Foe 2/2 Rogue");
        Assert.Equal("True,True,True,True,False,False", string.Join(",", ids.Select(x => Offered(game, x, "{1}{B}"))));
        Assert.False(Offered(game, ids[1], "{2}"));
        OnlyAsASorcery(game, ids[1], "{1}{B}");
        Pay(game, ids[1], "{1}{B}");
        Shows(game, "Rogue field; Rogue +Haste");
        Dies(game, ids[1]);
        Shows(game, "Rogue exile");
        Pay(game, ids[0], "{1}{B}");
        Go(game, Step.End);
        Shows(game, "Cleric exile; Warrior grave");
    }

    [Fact]
    public void Wild_Magic_Sorcerer_gives_the_first_spell_from_exile_cascade()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Wild-Magic Sorcerer", "{3}{R}");
        Assert.Equal("4/3", PT(game, it));
        Enter(game, "Theater of Horrors");
        Pile(game, "Ox 2/2 {3}, Elk 2/2 {3}");
        for (var i = 0; i < 2; i++) Begin(game, Step.Upkeep);
        Begin(game, Step.Main1);
        game.ChangeLife(P1, -1, "test");
        Pile(game, "Forest, Big 9/9 {5}, Twin 1/1 {3}, Hare 1/1 {2}, Under 1/1 {1}");
        // A spell from the hand doesn't count.
        As(game, Card("Plain 1/1"), "{1}{G}");
        As(game, Id(game, "Ox"), "{3}");
        Shows(game, "Ox field; Hare field; Under top");
        Assert.Equal("Big,Forest,Twin", Bottoms(game, 3));
        As(game, Id(game, "Elk"), "{3}");
        Shows(game, "Elk field; Under top");
    }

    [Theory]
    [InlineData("yes", 16, "TT")]
    [InlineData("no", 18, "UU")]
    public void Wort_the_Raidmother_gives_red_and_green_spells_conspire(string pays, int life, string goblins)
    {
        var game = Start(new Do("Goblin Warrior|P1"));
        var it = Play(game, "Wort, the Raidmother", "{4}{R}{G}");
        Assert.Equal(("3/3", "1/1 Red Green Creature Goblin Warrior, 1/1 Red Green Creature Goblin Warrior"), (PT(game, it), Made(game)));
        game.Emit(new Tapped(it));
        Say(game, "conspire", pays);
        Say(game, "choose a target", "P1");
        As(game, "Shock", "{R}");
        Assert.Equal((life, goblins), (Life(game, P1), Turned(game, [.. Tokens(game).Select(x => x.Id)])));
    }

    [Fact]
    public void Wort_the_Raidmother_gives_it_to_no_other_spell()
    {
        var game = Start(new Do("Goblin Warrior|P1"));
        Play(game, "Wort, the Raidmother", "{4}{R}{G}");
        Lay(game, "3 Blue 1/1 blue");
        As(game, "Opt", "{U}");
        As(game, Card("Ox 1/1 red"), "{1}{R}");
        Assert.Equal((0, 0), (Times(game, "conspire"), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Cloud_Planets_Champion_strikes_twice_while_equipped_in_your_turn()
    {
        var game = Start(new Do("Cloud, Planet's Champion"));
        var it = Play(game, "Cloud, Planet's Champion", "{3}{R}{W}");
        Assert.Equal("4/4", Is(game, it));
        var tools = Enter(game, "Hedron Blade");
        Lay(game, "Mine 2/2");
        // {2} less for Cloud, not for another.

        Pay(game, tools, "");
        Assert.Equal((it, "DoubleStrike,Indestructible"), (On(game, tools), All(game, it, "DoubleStrike", "Indestructible")));
        Turn(game, P1);
        Assert.Equal("", All(game, it, "DoubleStrike", "Indestructible"));
        Turn(game, P0);
        Say(game, "", "Mine");
        Pool(game, "{2}");
        game.Take(Abilities(game, tools).First(), P0);
        Settle(game);
        Assert.Equal((0, Id(game, "Mine"), ""), (game.P0().Pool.Total, On(game, tools), All(game, it, "DoubleStrike", "Indestructible")));
    }

    [Theory]
    [InlineData(1, 3, "Foe 3/4", "Foe 1/2")]
    [InlineData(4, 1, "Foe 0/1", "Foe 3/4")]
    [InlineData(6, 2, "Foe -2/1", "Foe 2/3")]
    public void Snowblind_shrinks_a_creature_by_snow_lands(int theirs, int mine, string home, string attacking)
    {
        var game = Start(new Do("Foe"));
        Lay(game, $"their Foe 4/5, {theirs} their Snow-Covered Forest, {mine} tapped Snow-Covered Plains, their Forest");
        Play(game, "Snowblind", "{3}{G}");
        Shows(game, home);
        Turn(game, P1);
        Declare(game, Id(game, "Foe"));
        Shows(game, attacking);
    }

    [Fact]
    public void Hundred_Battle_Veteran_returns_to_battle_with_a_finality_counter()
    {
        var game = Start();
        var it = Play(game, "Hundred-Battle Veteran", "{3}{B}");
        var ids = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        Assert.Equal("4/2", PT(game, it));
        Count(game, ids[0], "+1/+1", 2);
        Count(game, ids[0], "flying", 1);
        Count(game, ids[2], "stun", 1);
        Assert.Equal("4/2", PT(game, it));
        Count(game, ids[1], "+1/+1", 1);
        Assert.Equal("4/2", PT(game, it));
        Count(game, ids[1], "charge", 1);
        Assert.Equal("6/6", PT(game, it));
        Dies(game, it);
        As(game, it, "{3}{B}");
        Assert.Equal(("6/6", 1), (PT(game, it), Counters(game, it, "finality")));
        Count(game, ids[1], "charge", -1);
        Assert.Equal("6/6", PT(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Eidolon_of_Countless_Battles_counts_creatures_and_Auras()
    {
        var game = Start(new Do("Mine"));
        Lay(game, "their Foe 2/2");
        var it = Play(game, "Eidolon of Countless Battles", "{1}{W}{W}");
        Assert.Equal("1/1", PT(game, it));
        var ids = Lay(game, "Mine 2/2, worn Holy Strength, their Rival 2/2, worn their Holy Strength");
        Assert.Equal(("3/3", "3/4"), (PT(game, it), PT(game, ids[0])));
    }

    [Fact]
    public void Eidolon_of_Countless_Battles_is_bestowed()
    {
        var game = Start(new Do("Mine"));
        var mine = Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2")[0];
        var it = Way(game, "Eidolon of Countless Battles", "{2}{W}{W}", "with bestow");
        // Two creatures and itself, an Aura.
        Assert.Equal((mine, "5/5", "2/2"), (On(game, it), PT(game, mine), PT(game, Id(game, "Other"))));
        Dies(game, mine);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Red_Mages_Rapier_makes_a_Wizard_of_a_Hero()
    {
        var game = Start();
        var it = Play(game, "Red Mage's Rapier", "{1}{R}");
        var hero = Tokens(game).Single().Id;
        Assert.Equal((hero, "1/1 Colorless Creature Hero Wizard"), (On(game, it), Looks(game, hero)));
        Spell(game, "{1}", settle: false);
        Top1(game);
        Assert.Equal(("3/1", 1), (PT(game, hero), game.State.Stack.Count));
        Settle(game);
        As(game, Card("Mine 2/2"), "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("3/1", PT(game, hero));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, hero));
        Turn(game, P0);
        Say(game, "", "Mine");
        Pay(game, it, "{3}");
        Spell(game, "{1}");
        Assert.Equal(("1/1 Colorless Creature Hero", "4/2 Green Creature Bear Wizard"), (Looks(game, hero), Looks(game, Id(game, "Mine"))));
    }

    [Fact]
    public void The_Dominion_Bracelet_takes_over_their_next_turn()
    {
        var game = Start(new Do("Mine|P1"), new Do("P0"));
        var it = Play(game, "The Dominion Bracelet", "{2}");
        var mine = Mine(game, 3, 3);
        Pay(game, it, "{1}");
        Assert.Equal((mine, "4/4"), (On(game, it), PT(game, mine)));
        OnlyAsASorcery(game, mine, "{11}");
        Pay(game, mine, "{11}");
        Assert.Equal(("Exile", "3/3"), (Zones(game, it), PT(game, mine)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("18:20", Lives(game));
        Turn(game, P1);
        Say(game, "", "P1");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("18:18", Lives(game));
        Turn(game, P0);
        As(game, "Shock", "{R}", by: P1);
        Turn(game, P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("14:18", Lives(game));
    }

    [Theory]
    [InlineData("{1}{U}", "3/3", 1, 0)]
    [InlineData("{1}{B}", "3/3", 0, 1)]
    [InlineData("{U}{B}", "4/4", 1, 1)]
    [InlineData("{1}{R}", "2/2", 0, 0)]
    public void Helm_of_the_Ghastlord_serves_blue_and_black(string cost, string size, int drawn, int lost)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, cost: cost);
        for (var i = 0; i < 3; i++) Held(game, Trick(), P1);
        As(game, "Helm of the Ghastlord", "{3}{B}");
        Assert.Equal(size, PT(game, mine));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal((drawn, 3 - lost), (Hand(game), Hand(game, P1)));
        Hit(game, mine, P0, 1);
        Assert.Equal((drawn, 3 - lost), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("no", "Foe mine; their life 20")]
    [InlineData("yes", "Foe grave; their life 17")]
    public void Nazgul_Battle_Mace_annihilates_and_takes_what_is_sacrificed(string pays, string after)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Nazgûl Battle-Mace", "{5}");
        var ids = Lay(game, "Mine 2/2, their Foe 2/2");
        Pay(game, it, "{3}");
        Assert.Equal("Deathtouch,Menace", All(game, ids[0], "Deathtouch", "Menace"));
        var token = Put(game, Body("Copy") with { IsToken = true }, P1);
        game.Sacrifice(P1, token);
        Settle(game);
        Assert.Equal(0, Times(game, "", P1));
        Say(game, "", pays, P1);
        Declare(game, ids[0]);
        Shows(game, after);
        game.Sacrifice(P0, Put(game, Card("Own 1/1"), P0));
        Settle(game);
        Shows(game, "Own grave");
    }

    [Fact]
    public void Tannuk_Steadfast_Second_warps_artifacts_and_red_creatures()
    {
        var game = Start();
        var it = Play(game, "Tannuk, Steadfast Second", "{2}{R}{R}");
        var ids = Lay(game, "Mine 2/2, their Foe 2/2, hand Rock is Artifact {7}, hand Ember 5/5 red {6}{R}, hand Ox 2/2, hand Blaze is Sorcery {7}{R}, their hand Rival is Artifact {7}");
        Assert.Equal("False,True,False", string.Join(",", new[] { it, ids[0], ids[1] }.Select(x => Has(game, x, "Haste"))));
        Assert.Equal("True,True,False,False", string.Join(",", ids[2..6].Select(x => For(game, x, "{2}{R}", "with warp"))));
        foreach (var less in TooLittle("{2}{R}")) Assert.False(For(game, ids[3], less, "with warp"));
        As(game, ids[3], "{2}{R}", "with warp");
        Shows(game, "Ember field; Ember +Haste");
        Go(game, Step.End);
        Shows(game, "Ember exile");
        Assert.False(Playable(game, ids[3], "{6}{R}"));
        Turn(game, P1);
        Turn(game, P0);
        As(game, ids[3], "{6}{R}");
        Go(game, Step.End);
        Shows(game, "Ember field");
    }

    [Fact]
    public void Cairn_Wanderer_has_what_the_dead_had()
    {
        var game = Start();
        var it = Play(game, "Cairn Wanderer", "{4}{B}");
        string[] all = ["Flying", "Fear", "FirstStrike", "DoubleStrike", "Deathtouch", "Haste", "Lifelink", "Reach", "Trample", "Shroud", "Vigilance"];
        Assert.Equal(("4/4", "", true), (PT(game, it), All(game, it, all), Has(game, it, "Changeling")));
        var angel = Lay(game, "grave Serra Angel")[0];
        Assert.Equal("Flying,Vigilance", All(game, it, all));
        foreach (var keyword in all) Grave(game, Body("Dead" + keyword, keywords: keyword), P1);
        Grave(game, Body("Sly", keywords: "Hexproof Menace"));
        Settle(game);
        Assert.Equal(string.Join(",", all), All(game, it, all));
        Assert.Equal("", All(game, it, "Hexproof", "Menace", "Defender"));
    }

    [Fact]
    public void Cairn_Wanderer_gains_landwalk_and_protection()
    {
        var game = Start(null, new Do("Cairn Wanderer"));
        var it = Enter(game, "Cairn Wanderer");
        var foe = Lay(game, "their Foe 2/2 black, their Swamp")[0];
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        var wraith = Grave(game, "Bog Wraith", P1);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        game.MoveToZone(wraith, Zone.Exile);

        Grave(game, "White Knight");
        Hit(game, foe, it, 2);
        Assert.Equal(0, Damage(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
    }

    static string NameNow(Game game, ObjectId id) => Characteristics.AsCopied(game.State, game.State.Object(id)).Card.Name.Split(" // ")[^1];

    [Fact]
    public void Trinisphere_has_every_spell_cost_three_at_least()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Trinisphere", "{3}");
        var (shock, two, four) = (Held(game, "Shock"), Held(game, Creature("Two", cost: "{1}{B}")), Held(game, Creature("Four", cost: "{2}{B}{B}")));
        Assert.Equal((false, true), (For(game, shock, "{1}{R}"), For(game, shock, "{2}{R}")));
        Assert.False(For(game, shock, "{3}"));
        Assert.Equal((false, false, true), (For(game, two, "{1}{B}"), For(game, two, "{3}"), For(game, two, "{2}{B}")));
        Assert.Equal((false, true), (For(game, four, "{1}{B}{B}"), For(game, four, "{2}{B}{B}")));
        As(game, shock, "{R}{U}{U}");
        Assert.Equal(18, Life(game, P1));
        var theirs = Held(game, "Shock", P1);
        Assert.False(For(game, theirs, "{R}", by: P1));
        var free = Held(game, "Ornithopter");
        Assert.Equal((false, true), (For(game, free, "{2}"), For(game, free, "{3}")));
        game.Emit(new Tapped(it));
        Assert.Equal((true, true), (For(game, theirs, "{R}", by: P1), For(game, free, "")));
    }

    [Fact]
    public void Mobilizer_Mech_mobilizes_another_Vehicle()
    {
        var game = Start(new Do("Mine|Cart"));
        var it = Play(game, "Mobilizer Mech", "{1}{U}");
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
        var (cart, theirs) = (Put(game, Of("Cart", "Artifact", "Vehicle") with { Power = 2, Toughness = 5 }, P0), Put(game, Of("Wagon", "Artifact", "Vehicle") with { Power = 2, Toughness = 5 }, P1));
        var ids = Lay(game, "Mine 2/2");
        Assert.False(Offered(game, it, "", "crew"));
        var big = Lay(game, "Mine 3/3")[0];
        Pay(game, it, "", "crew");
        Assert.Equal(("Cart", "3/4 Blue Artifact Creature Vehicle", "2/5 Colorless Artifact Creature Vehicle", "Colorless Artifact Vehicle"), (Offer(game), Looks(game, it), Looks(game, cart), Looks(game, theirs)));
        Assert.True(Has(game, it, "Flying") && Tapped(game, big));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, cart));
    }

    [Fact]
    public void Absorbing_Man_becomes_a_copy_of_a_thing_until_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Absorbing Man", "{1}{G}{U}");
        Assert.Equal("4/4 Vigilance", Is(game, it));
        Lay(game, "Rock is Artifact, Charm is Enchantment, Forest, their Mind Stone, Mine 2/2");
        Put(game, Of("Veil", "Enchantment", "Aura"), P1);
        Say(game, "", "Mind Stone");
        Go(game, Step.Main2);
        Assert.Equal("4/4 Blue Green Creature Human Villain".Split(' ').Order(), Looks(game, it).Split(' ').Order());
        Go(game, Step.Main1);
        Assert.Equal("Charm,Forest,Mind Stone,Rock", Offer(game));
        Assert.Equal(("4/4 Colorless Artifact Creature Human Villain", "Absorbing Man", true, "C"), (Looks(game, it), NameNow(game, it), Has(game, it, "Vigilance"), TapsFor(game, it)));
        Assert.Contains("Legendary", Now(game, it).Supertypes);
        Turn(game, P1, Step.Main1);
        Assert.Equal("4/4 Colorless Artifact Creature Human Villain", Looks(game, it));
        Say(game, "", "no");
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.DoesNotContain("Artifact", Looks(game, it));
        Say(game, "", "Forest");
        Go(game, Step.Main1);
        Assert.Equal(("4/4 Colorless Creature Land Forest Human Villain", "G"), (Looks(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Mindlink_Mech_becomes_a_copy_of_its_crew()
    {
        var game = Start();
        var it = Play(game, "Mindlink Mech", "{2}{U}");
        Lay(game, "White Knight, Mine 3/3, Ashnod the Uncaring");
        Say(game, "", "White Knight");
        Pay(game, it, "", "crew");
        Assert.Equal(("4/3 White Artifact Creature Human Knight Vehicle", "White Knight"), (Looks(game, it), NameNow(game, it)));
        Assert.Equal("FirstStrike,Flying", All(game, it, "FirstStrike", "Flying"));
        Turn(game, P1);
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
        Say(game, "", "Ashnod the Uncaring");
        Pay(game, it, "", "crew");
        Assert.Equal("4/3 Blue Artifact Creature Vehicle", Looks(game, it));
        Say(game, "", "Mine");
        Pay(game, it, "", "crew");
        Assert.Equal(("4/3 Blue Artifact Creature Vehicle", true), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Assimilation_Aegis_makes_its_bearer_the_creature_it_took()
    {
        var game = Start(new Do("Serra Angel"));
        var ids = Lay(game, "their Serra Angel, Mine 2/2, Other 1/1");
        Count(game, ids[0], "+1/+1", 1);
        var it = Play(game, "Assimilation Aegis", "{1}{W}{U}");
        Assert.Equal(Zone.Exile, In(game, ids[0]));
        Say(game, "", "Mine");
        Pay(game, it, "{2}");
        Assert.Equal(("4/4 White Creature Angel", "4/4 Flying,Vigilance"), (Looks(game, ids[1]), Is(game, ids[1])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("4/4 White Creature Angel", Looks(game, ids[1]));
        Say(game, "", "Other");
        Pay(game, it, "{2}");
        Assert.Equal(("2/2 Green Creature Bear", "4/4 White Creature Angel"), (Looks(game, ids[1]), Looks(game, ids[2])));
        Dies(game, it);
        Assert.Equal(("1/1 Green Creature Bear", Zone.Battlefield, P1), (Looks(game, ids[2]), In(game, ids[0]), game.State.Object(ids[0]).Controller));
    }

    [Fact]
    public void Assimilation_Aegis_may_take_nothing()
    {
        var game = Start();
        var ids = Lay(game, "their Serra Angel, Mine 2/2");
        Say(game, "", "no");
        var it = Play(game, "Assimilation Aegis", "{1}{W}{U}");
        Say(game, "", "Mine");
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Battlefield, ids[1], "2/2 Green Creature Bear"), (In(game, ids[0]), On(game, it), Looks(game, ids[1])));
    }

    [Fact]
    public void Aurora_Phoenix_cascades_and_rises_when_another_spell_does()
    {
        var game = Start();
        Pile(game, "Forest, Big 9/9 {6}, Ox 2/2 {5}, Under 1/1");
        var dead = Grave(game, "Aurora Phoenix");
        As(game, Card("Plain 1/1"), "{1}{G}");
        Assert.Equal(Zone.Graveyard, In(game, dead));
        var it = Play(game, "Aurora Phoenix", "{4}{R}{R}");
        Assert.Equal(("5/3 Cascade,Flying", Zone.Hand), (Is(game, it), In(game, dead)));
        Shows(game, "Ox field; Under top");
        Assert.Equal("Big,Forest", Bottoms(game, 2));
    }

    [Theory]
    [InlineData("yes", 1)]
    [InlineData("no", 0)]
    public void Hedge_Shredder_plants_the_lands_it_mills(string mills, int lands)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Hedge Shredder", "{2}{G}{G}");
        Lay(game, "Mine 1/1");
        Pile(game, "Wasteland, Ox 2/2, Sanctum of Ugin, Urza's Mine, Under 1/1");
        Pay(game, it, "", "crew");
        Assert.Equal("5/5 Artifact Creature Green Vehicle".Split(' ').Order(), Looks(game, it).Split(' ').Order());
        Say(game, "", mills);
        Declare(game, it);
        Assert.Equal((lands, lands), (On(game, "Wasteland"), Buried(game)));
        if (lands == 1) Assert.True(Tapped(game, Id(game, "Wasteland")));
        // Lands from elsewhere, and of theirs, don't count.
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        game.Discard(P0, Held(game, "Taiga"));
        Top(game, "Tundra", P1);
        Say(game, "", "P1");
        As(game, "Tome Scour", "{U}");
        Shows(game, "Taiga grave; Tundra grave");
        if (lands == 0) return;
        Say(game, "", "P0");
        As(game, "Tome Scour", "{U}");
        Shows(game, "Sanctum of Ugin field; Urza's Mine field; Sanctum of Ugin tapped; Under grave");
    }

    [Theory]
    [InlineData("sacrifice", "Foe grave; tokens 0")]
    [InlineData("create", "Foe field; tokens 1")]
    public void The_Dalek_Emperor_has_them_choose_a_victim_or_a_Dalek(string choice, string after)
    {
        var game = Start();
        Lay(game, "Dalek 3/3 Dalek, their Rival 3/3 Dalek, their Foe 1/1");
        var it = Play(game, "The Dalek Emperor", "{4}{B}{R}");
        Assert.Equal("6/6", PT(game, it));
        Shows(game, "Dalek +Haste; Rival -Haste; The Dalek Emperor -Haste");
        Say(game, "", choice, P1);
        Say(game, "sacrifice", "Foe", P1);
        Go(game, Step.BeginCombat);
        Assert.Equal("You sacrifice a creature of your choice,Your opponent creates a 3/3 black dalek artifact creature token with menace", Parts(game, P1));
        Shows(game, after);
        if (choice == "create") Assert.Equal(("3/3 Black Artifact Creature Dalek", "3/3 Haste,Menace"), (Made(game), Is(game, Tokens(game).Single().Id)));
        Turn(game, P1, Step.BeginCombat);
        Shows(game, after);
    }

    [Fact]
    public void Crystalline_Giant_collects_ten_kinds_of_counters()
    {
        var game = Start();
        var it = Play(game, "Crystalline Giant", "{3}");
        Assert.Equal("3/3", PT(game, it));
        string[] kinds = ["flying", "first strike", "deathtouch", "hexproof", "lifelink", "menace", "reach", "trample", "vigilance", "+1/+1"];
        Turn(game, P1, Step.BeginCombat);
        for (var i = 1; i <= 11; i++)
        {
            Turn(game, P0, Step.BeginCombat);
            Assert.Equal(Math.Min(i, 10), kinds.Sum(x => Counters(game, it, x)));
            Assert.Equal(Math.Min(i, 10), game.State.Object(it).CountersInAll);
        }
        Assert.All(kinds, x => Assert.Equal(1, Counters(game, it, x)));
        Assert.Equal("4/4", PT(game, it));
        Assert.Equal("FirstStrike,Hexproof", All(game, it, "FirstStrike", "Hexproof"));
    }

    [Fact]
    public void Ghostly_Dancers_bring_back_an_enchantment_and_a_Spirit_for_each_that_enters()
    {
        var game = Start();
        Lay(game, "grave Charm is Enchantment, grave Ox 2/2, their grave Veil is Enchantment");
        Say(game, "", "Charm");
        var it = Play(game, "Ghostly Dancers", "{3}{W}{W}");
        Assert.Equal("2/5 Flying", Is(game, it));
        Shows(game, "Charm hand; Ox grave; Veil grave; tokens 0");
        As(game, Id(game, "Charm"), "{2}");
        Assert.Equal(("3/1 White Creature Spirit", true), (Made(game), Has(game, Tokens(game).Single().Id, "Flying")));
        Come(game, Card("Charm is Enchantment"), P1);
        Spell(game, "{1}", "Artifact");
        Shows(game, "tokens 1");
    }

    [Fact]
    public void Ghostly_Dancers_unlock_the_second_door_of_a_Room()
    {
        var game = Start();
        var room = As(game, "Smoky Lounge // Misty Salon", "{2}{R}");
        var unlocked = Game.FullyUnlocked(game.State.Object(room));
        Say(game, "", "unlock");
        Play(game, "Ghostly Dancers", "{3}{W}{W}");
        Assert.Equal((false, true), (unlocked, Game.FullyUnlocked(game.State.Object(room))));
        Assert.Equal("2/2 Blue Creature Spirit, 3/1 White Creature Spirit", Made(game));
    }

    [Fact]
    public void The_Fantastic_Four_choose_each_once_a_turn()
    {
        var game = Start();
        Say(game, "", "wall");
        var it = Play(game, "The Fantastic Four", "{R}{G}{W}{U}");
        Assert.Equal(("4/4", "0/4 Colorless Creature Wall", true), (PT(game, it), Made(game), Has(game, Tokens(game).Single().Id, "Defender")));
        Say(game, "", "damage");
        As(game, Card("Power 4/1"), "{1}{G}");
        Assert.Equal("20:17", Lives(game));
        As(game, Card("None 3/3"), "{1}{G}");
        Assert.Equal("20:17", Lives(game));
        Say(game, "", "counters>The Fantastic Four");
        As(game, Card("Tough 1/4"), "{1}{G}");
        Assert.Equal(2, Counters(game, it));
        Say(game, "", "draw");
        Spell(game, "{4}");
        Assert.Equal(1, Hand(game));
        Spell(game, "{4}");
        Assert.Equal((1, 1, 2, "20:17"), (Hand(game), Tokens(game).Count, Counters(game, it), Lives(game)));
        Turn(game, P1);
        Spell(game, "{4}", by: P1);
        Assert.Equal(1, Hand(game));
        Spell(game, "{4}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(3, "draw", 1, 1, 1)]
    [InlineData(3, "discard", 1, 0, 0)]
    [InlineData(2, "draw", 0, 0, 1)]
    public void Davros_Dalek_Creator_punishes_three_life_lost(int lost, string choice, int daleks, int mine, int theirs)
    {
        var game = Start();
        var it = Play(game, "Davros, Dalek Creator", "{1}{U}{B}{R}");
        Assert.Equal("3/4 Menace", Is(game, it));
        Held(game, Trick(), P1);
        game.ChangeLife(P1, -lost, "test");
        game.ChangeLife(P0, -5, "test");
        Say(game, "", choice, P1);
        Go(game, Step.End);
        Assert.Equal(lost < 3 ? "" : "Your opponent draws a card,You discard a card", lost < 3 ? "" : Parts(game, P1));
        Assert.Equal((daleks, mine, theirs), (Tokens(game).Count, Hand(game), Hand(game, P1)));
        if (daleks > 0) Assert.Equal(("3/3 Black Artifact Creature Dalek", true), (Made(game), Has(game, Tokens(game).Single().Id, "Menace")));
    }

    [Theory]
    [InlineData("{3}{W}", null, 1)]
    [InlineData("{3}{W}", "with emerge", 5)]
    public void Adipose_Offspring_multiplies_by_the_toughness_given_up(string mana, string way, int tokens)
    {
        var game = Start(new Do("Ox"));
        var ox = Lay(game, "grown Ox 1/4")[0];
        var it = Held(game, "Adipose Offspring");
        if (way is not null) Assert.False(For(game, it, "{2}{W}", way));
        As(game, it, mana, way);
        Assert.Equal((tokens, way is null ? Zone.Battlefield : Zone.Graveyard, "2/2"), (Tokens(game).Count, In(game, ox), PT(game, it)));
        Assert.All(Tokens(game), x => Assert.Equal("2/2 White Creature Alien", Looks(game, x.Id)));
    }

    [Fact]
    public void Lily_Bowen_Raging_Grandma_doubles_until_she_is_too_strong()
    {
        var game = Start();
        var it = Play(game, "Lily Bowen, Raging Grandma", "{3}{G}");
        Assert.Equal("2/2 Vigilance", Is(game, it));
        Turn(game, P1, Step.Upkeep);
        foreach (var size in new[] { "4/4", "8/8", "16/16", "32/32" })
        {
            Begin(game, Step.Upkeep);
            Assert.Equal((size, 20), (PT(game, it), Life(game)));
        }
        Begin(game, Step.Upkeep);
        Assert.Equal(("1/1", 51), (PT(game, it), Life(game)));
    }

    [Fact]
    public void Gisela_the_Broken_Blade_melds_with_Bruna()
    {
        var game = Start();
        var it = Play(game, "Gisela, the Broken Blade // Brisela, Voice of Nightmares", "{2}{W}{W}");
        Assert.Equal("4/3 FirstStrike,Flying,Lifelink", Is(game, it));
        Go(game, Step.End);
        Assert.Equal("4/3", PT(game, it));
        var bruna = Put(game, "Bruna, the Fading Light // Brisela, Voice of Nightmares");
        game.Emit(new CombatEnded());
        Turn(game, P1, Step.End);
        Assert.Equal("4/3", PT(game, it));
        Turn(game, P0, Step.End);
        var brisela = Assert.Single(game.State.Battlefield);
        Assert.Equal(("Brisela, Voice of Nightmares", "9/10 FirstStrike,Flying,Lifelink,Vigilance", "9/10 Colorless Creature Angel Eldrazi"), (NameNow(game, brisela.Id), Is(game, brisela.Id), Looks(game, brisela.Id)));
        Assert.False(Castable(game, Held(game, Creature("Three", cost: "{3}"), P1), "{3}", P1));
        Turn(game, P1);
        Assert.False(Castable(game, Held(game, Creature("Three", cost: "{3}"), P1), "{3}", P1));
        Assert.True(Castable(game, Held(game, Creature("Four", cost: "{4}"), P1), "{4}", P1));
        Dies(game, brisela.Id);
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, bruna));
    }

    [Fact]
    public void Gisela_the_Broken_Blade_melds_only_with_a_Bruna_you_own()
    {
        var game = Start();
        var it = Enter(game, "Gisela, the Broken Blade // Brisela, Voice of Nightmares");
        var bruna = Put(game, "Bruna, the Fading Light // Brisela, Voice of Nightmares", P1);
        Give(game, bruna, P0);
        Go(game, Step.End);
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, bruna));
        Assert.Equal("4/3", PT(game, it));
    }

    [Theory]
    [InlineData(5, 1, 2)]
    [InlineData(3, 1, 0)]
    [InlineData(2, 0, 0)]
    public void Boreas_Charger_fetches_as_many_Plains_as_they_are_ahead(int theirs, int landed, int held)
    {
        var game = Start();
        Lay(game, $"2 tapped Forest, {theirs} their Forest");
        for (var i = 0; i < 4; i++) Put(game, Cards.Basic("Plains"), P0, Zone.Library);
        var it = Play(game, "Boreas Charger", "{2}{W}");
        Assert.Equal("2/1 Flying", Is(game, it));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((landed, held + 1, landed), (On(game, "Plains"), Hand(game), game.State.Battlefield.Count(x => x.Tapped && x.Card.Name == "Plains")));
    }

    [Fact]
    public void Obscura_Ascendancy_climbs_a_step_for_each_mana_value()
    {
        var game = Start();
        var it = Play(game, "Obscura Ascendancy", "{W}{U}{B}");
        Spell(game, "{2}");
        Assert.Equal(0, Counters(game, it, "soul"));
        Spell(game, "{1}", by: P1);
        Assert.Equal(0, Counters(game, it, "soul"));
        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal(i - 1, Tokens(game).Count);
            Spell(game, $"{{{i}}}");
            Assert.Equal((i, i), (Counters(game, it, "soul"), Tokens(game).Count));
            Assert.Equal(i < 5 ? "2/2" : "5/5", PT(game, Tokens(game)[0].Id));
        }
        Assert.Equal("5/5 White Creature Spirit", Looks(game, Tokens(game)[0].Id));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Lay(game, "Mine 2/2, their Foe 2/2 Spirit");
        Shows(game, "Mine 2/2; Foe 2/2");
        Spell(game, "{5}");
        Assert.Equal(5, Counters(game, it, "soul"));
    }

    [Fact]
    public void Haphazard_Bombardment_destroys_what_it_aimed_at_one_by_one()
    {
        var game = Start();
        var ids = Lay(game, "their A 1/1, their B is Artifact, their Forest, their C 1/1, their D 1/1, their Charm is Enchantment, Mine 1/1");
        Say(game, "", "A|B|Forest|C");
        var it = Play(game, "Haphazard Bombardment", "{5}{R}");
        Assert.Equal("A,B,C,D,Forest", Offer(game));
        Assert.Equal("1,1,1,1,0,0,0", Counted(game, "aim", ids));
        Turn(game, P1, Step.End);
        Assert.Equal(6, game.State.Battlefield.Count(x => x.Controller == P1));
        for (var left = 3; left >= 1; left--)
        {
            Turn(game, P0, Step.End);
            Assert.Equal((left, 2), (ids[..4].Count(x => In(game, x) == Zone.Battlefield), game.State.Battlefield.Count(x => x.Controller == P1 && Counters(game, x.Id, "aim") == 0)));
        }
        Turn(game, P0, Step.End);
        Assert.Equal(1, ids[..4].Count(x => In(game, x) == Zone.Battlefield));
    }

    [Fact]
    public void Haphazard_Bombardment_passes_over_the_indestructible_and_counts_only_theirs()
    {
        var game = Start();
        var ids = Lay(game, "their Darksteel Citadel, their Darksteel Myr, their Darksteel Relic, their Foe 1/1, Mine 1/1");
        Play(game, "Haphazard Bombardment", "{5}{R}");
        Assert.Equal("1,1,1,1,0", Counted(game, "aim", ids));
        Go(game, Step.End);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Graveyard", Zones(game, ids[..4]));
    }

    [Theory]
    [InlineData(4, true, 4)]
    [InlineData(4, false, 3)]
    [InlineData(3, false, 3)]
    public void Negative_Zone_Portal_fills_until_it_collapses(int creatures, bool won, int left)
    {
        var game = Start();
        var it = Play(game, "Negative Zone Portal", "{2}");
        Lay(game, "grave Own 1/1, their grave Shock, " + string.Join(", ", Enumerable.Range(0, creatures).Select(x => "their grave Foe 1/1")));
        Say(game, "", "Shock");
        Pay(game, it, "{2}{T}");
        Assert.DoesNotContain("Own", Offer(game));
        Assert.Equal((0, "Shock"), (Hand(game), ExileOf(game, P1)));
        Say(game, "", "Foe");
        for (var i = 1; i <= creatures; i++)
        {
            game.Emit(new Untapped(it));
            Pay(game, it, "{2}{T}");
            Assert.Equal(i, Hand(game));
        }
        Toss(game, won);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(creatures + 1, game.State.Player(P1).Exile.Count);
        Turn(game, P0);
        Toss(game, won);
        Begin(game, Step.Upkeep);
        Assert.Equal((left + 1 == creatures + 1 ? creatures + 1 : creatures, creatures == 4 && !won ? 1 : 0), (game.State.Player(P1).Exile.Count, Hand(game, P1)));
        Shows(game, "Negative Zone Portal " + (creatures == 4 && !won ? "grave" : "field"));
    }

    [Fact]
    public void River_Songs_Diary_keeps_spells_and_casts_one_at_random()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "River Song's Diary", "{3}");
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        As(game, Card("Ox 1/1"), "{1}{G}");
        Assert.Equal((("Shock", "Shock"), "18:18"), ((ExileOf(game), ExileOf(game, P1)), Lives(game)));
        // Not one cast from a graveyard, nor one that is countered.
        As(game, Grave(game, "Firebolt"), "{4}{R}", "with flashback");
        As(game, "Shock", "{R}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("18:14", Lives(game));
        As(game, "Shock", "{R}");
        Assert.Equal("18:12", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("18:12", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("18:10", Lives(game));
        // The one cast is gone from it: three are left.
        Assert.Equal(1, Buried(game) + Buried(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("18:10", Lives(game));
    }

    [Fact]
    public void Lux_Artillery_gives_artifact_creatures_sunburst()
    {
        var game = Start();
        var it = Play(game, "Lux Artillery", "{4}");
        var golem = Held(game, Thing("Golem", "{4}", "Artifact", "Creature"));
        As(game, golem, "{1}{R}{G}{W}");
        var (ox, rock) = (As(game, Card("Ox 1/1"), "{1}{G}"), As(game, Card("Rock is Artifact"), "{U}{W}"));
        Assert.Equal("3,0,0", Counted(game, "+1/+1", golem, ox, rock));
        Count(game, it, "charge", 26);
        Go(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Lay(game, "their grown Foe 1/1, grown Charm is Enchantment");
        Go(game, Step.End);
        Assert.Equal("20:20", Lives(game));
        Count(game, ox, "stun", 1);
        Turn(game, P1, Step.End);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.End);
        Assert.Equal("20:10", Lives(game));
    }

    [Fact]
    public void Colfenors_Urn_gives_three_tough_ones_back()
    {
        var game = Start();
        var it = Play(game, "Colfenor's Urn", "{3}");
        var ids = Lay(game, "A 1/4, B 5/5, C 2/3, D 1/4, E 1/4, their Foe 4/4, Lent 4/4");
        Say(game, "", "no");
        Dies(game, ids[4]);
        Say(game, "", "yes");
        foreach (var id in new[] { ids[0], ids[2], ids[5], ids[1] }) Dies(game, id);
        Shows(game, "A exile; B exile; C grave; E grave; Foe grave");
        Turn(game, P1, Step.End);
        Shows(game, "A exile; Colfenor's Urn field");
        Dies(game, ids[3]);
        Shows(game, "D exile");
        Go(game, Step.End);
        Shows(game, "A field; B field; D field; C grave; Colfenor's Urn grave");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bronzehide_Lion_returns_as_an_Aura(bool company)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Bronzehide Lion", "{G}{W}");
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{G}{W}");
        Assert.True(Has(game, it, "Indestructible"));
        var ids = Lay(game, company ? "Mine 2/2, their Foe 2/2" : "their Foe 2/2");
        Dies(game, it);
        if (!company)
        {
            Assert.Equal(Zone.Graveyard, In(game, it));
            return;
        }
        Assert.Equal((ids[0], "Enchantment Aura", false), (On(game, it), string.Join(" ", Now(game, it).Types.Concat(Now(game, it).Subtypes)), Now(game, it).Types.Contains("Creature")));
        Pay(game, it, "{G}{W}");
        Assert.True(Has(game, ids[0], "Indestructible"));
        Pool(game, "{G}{W}");
        Assert.Single(Abilities(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1);
        Assert.False(Has(game, ids[0], "Indestructible"));
    }

    [Fact]
    public void Harold_and_Bob_First_Numens_root_in_a_Forest()
    {
        var game = Start(new Do("Taiga"));
        var it = Play(game, "Harold and Bob, First Numens", "{2}{G}");
        Assert.Equal("3/3 Reach,Vigilance", Is(game, it));
        var ids = Lay(game, "tapped Forest, Taiga, tapped their Forest, tapped Plains");
        Dies(game, it);
        Assert.Equal(("Forest,Taiga", ids[1], "Enchantment Aura", false), (Offer(game), On(game, it), string.Join(" ", Now(game, it).Types.Concat(Now(game, it).Subtypes)), Has(game, it, "Reach")));
        Say(game, "", "blue");
        Pay(game, ids[1], "{T}", "three", left: 3, settle: false);
        Assert.Equal((0, 3), (game.State.Stack.Count, game.P0().Pool.Of(Color.Blue)));
        Assert.Equal(2, game.P0().CountersOf("rad"));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Harold_and_Bob_First_Numens_need_a_Forest()
    {
        var game = Start();
        var it = Enter(game, "Harold and Bob, First Numens");
        Lay(game, "Plains, their Forest");
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 1, 1)]
    [InlineData(false, 0, 0)]
    public void Warriors_Resolve_trains_and_draws(bool together, int counters, int drawn)
    {
        var game = Start();
        Play(game, "Warrior's Resolve", "{2}{W}");
        var ids = Lay(game, "Big 3/3, Small 1/1, grown Idle 1/1, their grown Foe 1/1");
        Fight(game, together ? [ids[0], ids[1]] : [ids[1]]);
        Assert.Equal((0, counters), (Counters(game, ids[0]), Counters(game, ids[1])));
        Go(game, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void Sidequest_Card_Collection_turns_at_eight_cards(int dead, bool turned)
    {
        var game = Start(new Do("Trick|Ox"));
        Pile(game, "Ox 2/2, Trick is Sorcery, Keep is Instant");
        Lay(game, $"{dead} grave Forest");
        var it = Play(game, "Sidequest: Card Collection // Magicked Card", "{3}{U}");
        Assert.Equal(("Keep", dead + 2), (HandOf(game), Buried(game)));
        Go(game, Step.End);
        if (!turned)
        {
            Assert.Equal("Blue Enchantment", Looks(game, it));
            return;
        }
        Assert.Equal("Artifact Vehicle", Looks(game, it).Replace("Blue ", "").Replace("Colorless ", ""));
        Lay(game, "Mine 1/1");
        Pay(game, it, "", "crew");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Robber_of_the_Rich_steals_from_a_fuller_hand()
    {
        var game = Start();
        var it = Play(game, "Robber of the Rich", "{1}{R}");
        Assert.Equal("2/2 Haste,Reach", Is(game, it));
        var ids = Lay(game, "their hand A 1/1, their hand B 1/1, hand C 1/1, hand D 1/1, Rogue 1/1 Rogue, Mine 1/1");
        Pile(game, "Ox 2/2 white, Wasteland, Under 1/1", P1);
        Declare(game, it);
        Assert.Equal("", ExileOf(game, P1));
        game.MoveToZone(ids[3], Zone.Library);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Shows(game, "Ox exile");
        Strike(game);
        Go(game, Step.Main2);
        Assert.True(Playable(game, Id(game, "Ox"), "{B}{B}"));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, Id(game, "Ox"), "{B}{B}"));
        Fight(game, [ids[5]]);
        Go(game, Step.Main2);
        Assert.False(Playable(game, Id(game, "Ox"), "{B}{B}"));
        Turn(game, P0);
        Fight(game, [ids[4]]);
        Go(game, Step.Main2);
        As(game, Id(game, "Ox"), "{B}{B}");
        Shows(game, "Ox mine; Ox field");
    }

    [Fact]
    public void Robber_of_the_Rich_lets_no_land_be_played()
    {
        var game = Start();
        var it = Enter(game, "Robber of the Rich");
        Held(game, Trick(), P1);
        var land = Pile(game, "Wasteland", P1)[0];
        Fight(game, [it]);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Exile, false), (In(game, land), Playable(game, land)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Vampire_Socialite_feasts_after_a_loss_of_life(bool lost, int counters)
    {
        var game = Start();
        var ids = Lay(game, "Bat 1/1 Vampire, Mine 1/1, their Foe 1/1 Vampire");
        game.ChangeLife(P0, -2, "test");
        if (lost)
        {
            game.ChangeLife(P1, -1, "test");
            game.ChangeLife(P1, 3, "test");
        }
        var it = Play(game, "Vampire Socialite", "{B}{R}");
        Assert.Equal(("2/2 Menace", $"{counters},0,0"), (Is(game, it), Counted(game, "+1/+1", ids)));
        var (late, other) = (As(game, Card("Late 1/1 Vampire"), "{1}{G}"), As(game, Card("Other 1/1"), "{1}{G}"));
        Assert.Equal($"{counters},0,0", Counted(game, "+1/+1", late, other, it));
        Turn(game, P1);
        var next = Cast(game, Card("Next 1/1 Vampire"), P1);
        Assert.Equal(0, Counters(game, next));
        Turn(game, P0);
        Assert.Equal(0, Counters(game, As(game, Card("Last 1/1 Vampire"), "{1}{G}")));
    }

    [Theory]
    [InlineData("discard", "their life 20; their hand 0; Foe field")]
    [InlineData("sacrifice", "their life 20; their hand 1; Foe grave")]
    [InlineData("no", "their life 17; their hand 1; Foe field")]
    public void Zoyowa_Lava_Tongue_burns_who_gives_nothing_up(string pick, string after)
    {
        var game = Start();
        var it = Play(game, "Zoyowa Lava-Tongue", "{B}{R}");
        Assert.Equal("2/2 Deathtouch", Is(game, it));
        Lay(game, "their Foe 2/2, their hand Trick is Sorcery");
        Say(game, "", pick, P1);
        Say(game, "sacrifice a", "Foe", P1);
        Say(game, "pay one of the costs", pick, P1);
        Go(game, Step.End);
        Shows(game, "their life 20; their hand 1; Foe field");
        Turn(game, P0);
        Grave(game, Trick());
        Go(game, Step.End);
        Shows(game, "their life 20; their hand 1; Foe field");
        Turn(game, P0);
        Grave(game, Card("Ox 1/1"));
        Go(game, Step.End);
        Shows(game, after);
    }

    [Fact]
    public void Taigam_Ojutai_Master_gives_rebound_once_he_has_attacked()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Taigam, Ojutai Master", "{2}{W}{U}");
        Assert.Equal("3/4", PT(game, it));
        As(game, "Shock", "{R}");
        Assert.Equal(("20:18", "Shock"), (Lives(game), GraveOf(game)));
        Fight(game, [it]);
        Go(game, Step.Main2);
        As(game, Grave(game, "Firebolt"), "{4}{R}", "with flashback");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(("20:10", "Firebolt,Lightning Bolt"), (Lives(game), ExileOf(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:10", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("20:7", "Lightning Bolt,Shock", "Firebolt"), (Lives(game), GraveOf(game), ExileOf(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("20:7", Lives(game));
    }

    [Theory]
    [InlineData("Shock", "{R}", "life 20; their life 18")]
    [InlineData("Wyrm 2/2 Dragon", "{1}{G}", "Wyrm field")]
    [InlineData("Ox 2/2", "{1}{G}", "Ox grave")]
    public void Taigam_Ojutai_Master_keeps_your_spells_from_being_countered(string spell, string mana, string after)
    {
        var game = Start(new Do("P1"), new Do("Shock|Wyrm|Ox"));
        Enter(game, "Taigam, Ojutai Master");
        As(game, Card(spell), mana, settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Shows(game, after);
    }

    [Fact]
    public void Sudden_Salvation_gives_each_of_them_back_to_its_owner()
    {
        var game = Start(new Do("Mine|Foe|Stone"));
        var ids = Lay(game, "Mine 2/2, their Foe 2/2, Stone is Artifact, grave Old 2/2");
        foreach (var id in ids[..3]) game.MoveToZone(id, Zone.Graveyard);
        As(game, "Sudden Salvation", "{2}{W}{W}");
        Assert.Equal("Foe,Mine,Stone", Offer(game));
        Shows(game, "Mine mine; Foe theirs; Stone mine; Mine tapped; Foe tapped; Stone tapped; Old grave");
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Big", "Small|Other", 0)]
    [InlineData("Small|Other", "Big", 2)]
    public void Mighty_Servant_of_Leuk_o_heeds_only_its_first_crew(string first, string second, int drawn)
    {
        var game = Start();
        var it = Put(game, "Mighty Servant of Leuk-o");
        Lay(game, "Big 4/4, Small 2/2, Other 2/2");
        foreach (var crew in new[] { first, second })
        {
            Say(game, "", crew);
            Pay(game, it, "", "crew");
        }
        Shows(game, "Big tapped; Small tapped; Other tapped");
        Declare(game, it);
        Strike(game);
        Assert.Equal((14, drawn), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, "Stone tapped")]
    [InlineData(false, "Stone untapped")]
    public void Nanoform_Sentinel_has_triggered_though_there_was_nothing_to_untap(bool before, string after)
    {
        var game = Start();
        var it = Put(game, "Nanoform Sentinel");
        if (before)
        {
            game.Tap(it);
            Settle(game);
            game.Untap(it);
        }
        Lay(game, "2 Stone is Artifact");
        game.Tap(Id(game, "Stone"));
        game.Tap(it);
        Settle(game, "Stone");
        Shows(game, after);
    }

    [Fact]
    public void Aragorn_Company_Leader_passes_on_his_first_strike_counter()
    {
        var game = Start();
        var it = Put(game, "Aragorn, Company Leader");
        var mine = Lay(game, "Mine 2/2")[0];
        Say(game, "", "First strike");
        Say(game, "target", "Mine");
        Say(game, "bearer", "Mine");
        As(game, "Birthday Escape", "{U}");
        Assert.Equal("1,1", Counted(game, "first strike", it, mine));
        Assert.Equal((true, true), (Has(game, it, "FirstStrike"), Has(game, mine, "FirstStrike")));
    }

    [Theory]
    [InlineData("discard", 20, 1)]
    [InlineData("deals", 18, 2)]
    public void Sycorax_Commander_has_them_choose_in_their_own_words(string choice, int life, int hand)
    {
        var game = Start();
        Lay(game, "their hand Shock, their hand Forest");
        Say(game, "", choice, P1);
        Play(game, "Sycorax Commander", "{2}{B}{R}");
        Assert.Equal("You discard all the cards in your hand, then draw that many cards minus one,This creature deals damage to you equal to the number of cards in your hand", Parts(game, P1));
        Assert.Equal((life, hand), (Life(game, P1), Hand(game, P1)));
    }

    /// <summary>The parts of the choice last put to a player, as they were said.</summary>
    static string Parts(Game game, PlayerId who) => string.Join(",", Of(game, who).Asked.OfType<ChooseOne>().Last().Options);
}
