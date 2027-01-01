using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 118: what is done only if something was paid, sacrificed or exiled first, spells and abilities copied, tokens that are copies, and triggers that do two things.</summary>
public sealed class Parcel118Tests : CardPlay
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

    [Theory]
    [InlineData("Mine", "Mine hand; Other field", 2)]
    [InlineData("no", "Mine field; Other field", 1)]
    public void Kaito_Dancing_Shadow_acts_twice_if_a_hitter_goes_home(string pick, string after, int times)
    {
        var game = Start();
        var kaito = Play(game, "Kaito, Dancing Shadow", "{2}{U}{B}");
        var ids = Lay(game, "Mine 2/2, Other 2/2, Idle 2/2");
        Say(game, "", pick);
        Fight(game, [ids[0], ids[1]]);
        Combat(game, Step.Main2, []);
        if (times == 2) Assert.Equal("Mine,Other", Offer(game));
        Shows(game, after + "; Idle field; their life 16");
        var (held, done) = (Hand(game), 0);
        for (; done < 5 && Abilities(game, kaito).Count > 0; done++) Loyal(game, kaito, "[0]");
        Assert.Equal((times, times, 3), (done, Hand(game) - held, Loyalty(game, kaito)));
    }

    [Fact]
    public void Kaito_Dancing_Shadow_holds_a_creature_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var kaito = Play(game, "Kaito, Dancing Shadow", "{2}{U}{B}");
        var ids = Lay(game, "Mine 2/2, their Foe 2/2, their Free 2/2");
        Loyal(game, kaito, "[+1]");
        Assert.Equal(4, Loyalty(game, kaito));
        Say(game, "", "no");
        Declare(game, ids[0]);
        Assert.Equal("Free", Blocks(game, (ids[1], ids[0]), (ids[2], ids[0])));
        Turn(game, P1);
        Assert.Equal("Free", Declare(game, ids[1], ids[2]));
        Turn(game, P0);
        var next = Mine(game, 2, 5);
        Declare(game, next);
        Assert.Equal("Foe", Blocks(game, (ids[1], next)));
    }

    [Fact]
    public void Kaito_Dancing_Shadow_makes_a_Drone_that_drains_as_it_leaves()
    {
        var game = Start();
        var kaito = Play(game, "Kaito, Dancing Shadow", "{2}{U}{B}");
        Loyal(game, kaito, "[-2]");
        var drone = Tokens(game).Single().Id;
        Assert.Equal((1, "2/2 Colorless Artifact Creature Drone", "2/2 Deathtouch", "20:20"), (Loyalty(game, kaito), Looks(game, drone), Is(game, drone), Lives(game)));
        game.MoveToZone(drone, Zone.Exile);
        Settle(game);
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Ashnod_the_Uncaring_copies_an_ability_something_was_sacrificed_for()
    {
        var game = Start(new Do("P1|Mine"));
        var it = Play(game, "Ashnod the Uncaring", "{2}{U}{B}{R}");
        Lay(game, "Mogg Fanatic, Goblin Bombardment, Prodigal Sorcerer, Rod of Ruin, Lotus Petal, Mine 1/1, their Foe 1/9");
        Assert.Equal("1/4 Deathtouch", Is(game, it));
        Pay(game, Id(game, "Mogg Fanatic"), settle: false);
        Settle(game, "Foe");
        Shows(game, "Mogg Fanatic grave; their life 19; Foe d1");
        // An enchantment's ability, one with nothing sacrificed, and one whose mana a sacrificed artifact made.
        Pay(game, Id(game, "Goblin Bombardment"));
        Shows(game, "Mine grave; their life 18; Foe d1");
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}");
        Shows(game, "their life 17; Foe d1");
        Pool(game, "{2}");
        game.Take(Abilities(game, Id(game, "Rod of Ruin")).Single(), P0);
        Settle(game);
        Shows(game, "Lotus Petal grave; their life 16; Foe d1");
    }

    [Fact]
    public void Ashnod_the_Uncaring_need_not_copy_and_ignores_their_abilities()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Ashnod the Uncaring", "{2}{U}{B}{R}");
        Lay(game, "Mogg Fanatic, their Mogg Fanatic");
        Pay(game, Id(game, "Mogg Fanatic"), settle: false);
        Settle(game, "no");
        Assert.Equal("20:19", Lives(game));
        Pay(game, game.State.Battlefield.Single(x => x.Controller == P1).Id, by: P1);
        Assert.Equal("19:19", Lives(game));
    }

    [Theory]
    [InlineData(4, "yes", "Mine,One,Zero", "One,Zero")]
    [InlineData(2, "yes", "Mine,One", "One,Zero")]
    [InlineData(4, "no", "Mine", "")]
    public void Arni_Metalbrow_brings_ever_smaller_creatures_into_the_attack(int lands, string pays, string attacking, string offered)
    {
        var game = Start(new Do("One|Zero"));
        Play(game, "Arni Metalbrow", "{2}{R}");
        var mine = Lay(game, $"Mine 2/2, hand One 1/1 {{1}}, hand Zero 1/1 {{0}}, hand Two 2/2, {lands} Mountain")[0];
        if (pays == "no") Say(game, "", "no");
        Declare(game, mine);
        Assert.Equal(attacking, Attackers(game));
        Assert.Equal(offered, string.Join(";", Of(game).Offers.Select(x => x.Names)));
        Shows(game, "Two hand");
        if (pays != "no") Shows(game, "One tapped");
        Assert.Equal(pays == "no" ? 0 : lands, game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped));
    }

    [Theory]
    [InlineData("yes", "4/3", 0)]
    [InlineData("no", "2/3", 1)]
    public void Aetherstream_Leopard_spends_its_energy_to_hit_harder(string pays, string size, int left)
    {
        var game = Start();
        var it = Play(game, "Aetherstream Leopard", "{2}{G}");
        Assert.Equal((1, "2/3 Trample"), (Energy(game), Is(game, it)));
        Say(game, "", pays);
        Declare(game, it);
        Assert.Equal((size, left), (PT(game, it), Energy(game)));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
        Charge(game, 0);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData("Shock", "{R}", "Big", "Foe -1/-1=2; Foe d0; Big -1/-1=2; Big d0")]
    [InlineData("Shock", "{R}", "no", "Foe -1/-1=0; Foe d2; Big d0")]
    [InlineData("Jagged Lightning", "{3}{R}{R}", "yes", "Foe -1/-1=0; Foe d3; Big -1/-1=0; Big d3")]
    public void Spinerock_Tyrant_copies_a_spell_with_one_target_and_makes_both_wither(string spell, string mana, string pick, string after)
    {
        var game = Start(new Do("Foe|Big"));
        var it = Play(game, "Spinerock Tyrant", "{3}{R}{R}");
        Assert.Equal("6/6 Flying,Wither", Is(game, it));
        Lay(game, "their Foe 5/5, their Big 6/6");
        As(game, spell, mana, settle: false);
        Settle(game, pick);
        Shows(game, after);
    }

    [Fact]
    public void Guiding_Hydra_gives_a_counter_to_each_other_creature()
    {
        var game = Start();
        var it = As(game, "Guiding Hydra", "{3}{W}");
        Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2");
        Assert.Equal("4/3", PT(game, it));
        Go(game, Step.BeginCombat);
        Shows(game, "Guiding Hydra 3/2; Mine x1; Other x1; Foe x0");
        Turn(game, P1, Step.BeginCombat);
        Turn(game, P0);
        Say(game, "", "no");
        Go(game, Step.BeginCombat);
        Shows(game, "Guiding Hydra 3/2; Mine x1; Other x1; Foe x0");
    }

    [Theory]
    [InlineData(3, "yes", "6/3", 4)]
    [InlineData(3, "no", "4/2", 5)]
    [InlineData(2, "yes", "4/2", 4)]
    public void Overclocked_Electromancer_grows_doubles_its_power_and_recharges(int energy, string pays, string size, int after)
    {
        var game = Start();
        var it = Play(game, "Overclocked Electromancer", "{2}{R}");
        var foe = Lay(game, "their Foe 1/2")[0];
        Charge(game, energy);
        Say(game, "", pays);
        Fight(game, [it], (foe, it));
        Assert.Equal((size, after, Zone.Graveyard), (PT(game, it), Energy(game), In(game, foe)));
    }

    [Fact]
    public void Goblin_Bomb_gains_and_loses_fuse_counters_and_goes_off_at_five()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Goblin Bomb", "{1}{R}");
        foreach (var (won, flips, fuses) in new[] { (true, "yes", 1), (true, "yes", 2), (false, "yes", 1), (true, "no", 1), (false, "yes", 0), (false, "yes", 0) })
        {
            Toss(game, won);
            Say(game, "", flips);
            Begin(game, Step.Upkeep);
            Assert.Equal(fuses, Counters(game, it, "fuse"));
        }
        Hush(game);
        Toss(game, true);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Counters(game, it, "fuse"));
        Count(game, it, "fuse", 4);
        Assert.False(Offered(game, it));
        Count(game, it, "fuse", 1);
        Pay(game, it);
        Assert.Equal(("20:0", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData("yes", "Kaito, Dancing Shadow", 3)]
    [InlineData("no", "", 5)]
    public void Urzas_Sylex_leaves_six_lands_each_and_finds_a_planeswalker(string pays, string found, int left)
    {
        var game = Start();
        var it = Play(game, "Urza's Sylex", "{3}");
        Lay(game, "7 tapped Plains, their 7 tapped Forest, their Foe 2/2, Mine 2/2, their Goblin Bomb");
        Shelve(game, "Kaito, Dancing Shadow");
        OnlyAsASorcery(game, it, "{2}{W}{W}{T}");
        Pay(game, it, "{2}{W}{W}{T}", settle: false);
        Mana(game, 1);
        Say(game, "{2}", pays);
        Settle(game);
        Shows(game, "Urza's Sylex exile; Foe grave; Mine grave; Goblin Bomb grave");
        Assert.Equal((found, left, 6, 6), (HandOf(game), game.P0().Pool.Total, On(game, "Plains"), On(game, "Forest", P1)));
    }

    [Theory]
    [InlineData("{7}", "yes", "Titan", "grave")]
    [InlineData("{7}", "no", "", "field")]
    [InlineData("{6}", "yes", "", "field")]
    [InlineData("{6}{G}", "yes", "", "field")]
    public void Sanctum_of_Ugin_is_sacrificed_for_a_colorless_creature_card(string cost, string wants, string found, string land)
    {
        var game = Start();
        var it = PlayLand(game, "Sanctum of Ugin");
        Assert.Equal("C", TapsFor(game, it));
        foreach (var card in new[] { Body("Titan", cost: "{8}"), Body("Elf", cost: "{G}"), Thing("Relic", "{1}", "Artifact") }) Put(game, card, P0, Zone.Library);
        Say(game, "", wants == "yes" ? "Titan" : "no");
        Cast(game, Thing("Engine", cost, "Artifact"));
        Assert.Equal(found, HandOf(game));
        Shows(game, "Engine field; Sanctum of Ugin " + land);
        if (found != "") Assert.Equal("Titan", Offer(game));
    }

    [Fact]
    public void Vraska_the_Silencer_makes_a_Treasure_of_the_fallen()
    {
        var game = Start();
        var it = Play(game, "Vraska, the Silencer", "{1}{B}{G}");
        Assert.Equal("3/3 Deathtouch", Is(game, it));
        Lay(game, "their Llanowar Elves, their Foe 2/2, Mine 2/2, 2 Swamp");
        var token = Put(game, Body("Copy") with { IsToken = true }, P1);
        Dies(game, token);
        Dies(game, Id(game, "Mine"));
        Shows(game, "Mine grave");
        var elves = Id(game, "Llanowar Elves");
        Dies(game, elves);
        Assert.Equal(("Green Artifact Treasure", true, P0, 1), (Looks(game, elves), Tapped(game, elves), game.State.Object(elves).Controller, game.State.Battlefield.Count(x => x.Card.Name == "Swamp" && x.Tapped)));
        // It keeps its own ability beside the new one.
        Assert.Equal("G", TapsFor(game, elves));
        Pool(game, "");
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Swamp").ToList()) game.Emit(new Tapped(land.Id));
        Say(game, "", "no");
        Dies(game, Id(game, "Foe"));
        Shows(game, "Foe grave");
    }

    [Fact]
    public void Vraska_the_Silencers_Treasure_is_sacrificed_for_red_mana()
    {
        var game = Start();
        Play(game, "Vraska, the Silencer", "{1}{B}{G}");
        Lay(game, "their Foe 2/2, Swamp");
        var foe = Id(game, "Foe");
        Dies(game, foe);
        game.Emit(new Untapped(foe));
        Pool(game, "");
        As(game, "Goblin Guide", "");
        Shows(game, "Goblin Guide field; Foe grave");
    }

    [Theory]
    [InlineData("{U}", "Sir field; Knight of the Mists field")]
    [InlineData("", "Sir grave; Knight of the Mists field")]
    public void Knight_of_the_Mists_destroys_a_Knight_unless_you_pay(string mana, string after)
    {
        var game = Start(new Do("Sir"), new Do("Sir"));
        var sir = Lay(game, "their Sir 2/2 Knight, their Foe 2/2")[0];
        As(game, "Death Ward", "{W}", by: P1);
        var it = Play(game, "Knight of the Mists", "{2}{U}", settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.True(Has(game, it, "Flanking"));
        Assert.Equal("Knight of the Mists,Sir", Offer(game));
        Shows(game, after + "; Foe field");
        Assert.False(Tapped(game, sir));
    }

    [Fact]
    public void Knight_of_the_Mists_alone_is_its_own_target()
    {
        var game = Start();
        Play(game, "Knight of the Mists", "{2}{U}");
        Shows(game, "Knight of the Mists grave");
    }

    [Theory]
    [InlineData(3, "yes", "Mine grave; Ox field; Elk top; Forest within")]
    [InlineData(3, "no", "Mine field; Forest top")]
    [InlineData(2, "yes", "Mine field; Forest top")]
    public void Dreamshaper_Shaman_trades_a_permanent_for_the_next_in_the_library(int lands, string pays, string after)
    {
        var game = Start(new Do("Mine"));
        Play(game, "Dreamshaper Shaman", "{5}{R}");
        Lay(game, $"Mine 2/2, {lands} Mountain");
        var deck = Deck(game, "Forest Rune:1:Instant Ox:3 Elk:2");
        if (pays == "no") Say(game, "", "no");
        Begin(game, Step.End);
        if (after.Contains("grave")) Assert.Equal(("Dreamshaper Shaman,Mine", "Forest,Rune", "Elk"), (Offer(game), Bottoms(game, 2), Tops(game, 1)));
        else Assert.Equal("Forest,Rune,Ox,Elk", Tops(game, 4));
        Assert.Equal(after.Contains("grave") ? "Graveyard,Battlefield" : "Battlefield,Library", Zones(game, Id(game, "Mine"), deck[2]));
        Assert.Equal(after.Contains("grave") ? 3 : 0, game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped));
    }

    [Theory]
    [InlineData("Mine", "Fireflux Squad,Ox")]
    [InlineData("no", "Fireflux Squad,Mine")]
    public void Fireflux_Squad_trades_an_attacker_for_the_next_creature(string pick, string attacking)
    {
        var game = Start();
        var it = Play(game, "Fireflux Squad", "{3}{R}");
        Assert.Equal("4/3 Haste", Is(game, it));
        var mine = Lay(game, "Mine 2/2, Idle 2/2")[0];
        Deck(game, "Forest Relic:1:Artifact Ox:3 Elk:2");
        Say(game, "", pick);
        Declare(game, it, mine);
        Assert.Equal(attacking, Attackers(game));
        if (pick == "no") return;
        Assert.Equal(("Mine", "Elk", "Forest,Relic"), (Offer(game), Tops(game, 1), Bottoms(game, 2)));
        Shows(game, "Mine exile; Ox tapped; Idle untapped");
    }

    [Theory]
    [InlineData("Swamp", "Swamp,Bug", "Elk,Forest,Ox,Rune")]
    [InlineData("nothing", "Bug", "Elk,Forest,Ox,Rune,Swamp")]
    [InlineData("no", "Ox,Forest,Elk,Rune,Swamp,Bug", "")]
    public void Fertile_Thicket_puts_a_basic_land_on_top(string pick, string tops, string bottoms)
    {
        var game = Start();
        Deck(game, "Ox:3 Forest Elk:2 Rune:1:Instant Swamp Bug:1");
        Say(game, "", pick);
        var it = PlayLand(game, "Fertile Thicket");
        Assert.True(Tapped(game, it));
        Assert.Equal((tops, bottoms), (Tops(game, tops.Split(',').Length), bottoms == "" ? "" : Bottoms(game, bottoms.Split(',').Length)));
        if (pick == "Swamp") Assert.Contains(Of(game).Offers, x => x.Names == "Forest,Swamp");
        Assert.Equal("G", TapsFor(game, it));
    }

    [Fact]
    public void Foster_finds_a_creature_when_yours_dies()
    {
        var game = Start();
        Play(game, "Foster", "{2}{G}{G}");
        Lay(game, "Mine 2/2, Other 2/2, their Foe 2/2, Swamp");
        Deck(game, "Forest Rune:1:Instant Ox:3 Elk:2");
        Dies(game, Id(game, "Foe"));
        Assert.Equal("Forest", Tops(game, 1));
        Dies(game, Id(game, "Mine"));
        Assert.Equal(("Ox", "Forest,Mine,Rune", "Elk", true), (HandOf(game), GraveOf(game), Tops(game, 1), Tapped(game, Id(game, "Swamp"))));
        Dies(game, Id(game, "Other"));
        Assert.Equal(("Ox", "Elk"), (HandOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData("yes", false, "exile", "Ox", "Forest,Rune")]
    [InlineData("no", false, "grave", "", "Gamekeeper")]
    [InlineData("yes", true, "hand", "", "")]
    public void Gamekeeper_exiled_from_the_graveyard_finds_a_creature(string pick, bool gone, string where, string found, string grave)
    {
        var game = Start();
        var it = Play(game, "Gamekeeper", "{3}{G}");
        Deck(game, "Forest Rune:1:Instant Ox:3 Elk:2");
        Say(game, "", pick);
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Shows(game, "Gamekeeper " + where);
        Assert.Equal((found, grave, found == "" ? "Forest" : "Elk"), (string.Join(",", game.State.Battlefield.Select(x => x.Card.Name)), GraveOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData("P1|Rock", "Foe,Forest,Plains", "Rock")]
    [InlineData("no", "Foe,Forest,Rock", "Plains")]
    public void Vendilion_Clique_puts_a_nonland_card_from_a_hand_under_the_library(string picks, string hand, string bottom)
    {
        var game = Start();
        Lay(game, "their hand Forest, their hand Rock is Artifact, their hand Foe 2/2");
        Say(game, "", "P1|Rock");
        Say(game, "You may", picks);
        var it = Play(game, "Vendilion Clique", "{1}{U}{U}");
        Assert.Equal("3/1 Flash,Flying", Is(game, it));
        Assert.Equal((hand, bottom, "Foe,Rock"), (HandOf(game, P1), Bottoms(game, 1, P1), picks == "no" ? "Foe,Rock" : Offer(game)));
    }

    [Theory]
    [InlineData("Beast", "Beast grave; Ox field; Elk top")]
    [InlineData("no", "Beast field; Norin the Wary top")]
    public void Kethek_Crucible_Goliath_trades_a_creature_for_a_lesser_one(string pick, string after)
    {
        var game = Start();
        Play(game, "Kethek, Crucible Goliath", "{2}{B}{R}");
        Lay(game, "Beast 3/3 {3}, top Elk 1/1 {1}, top Ox 2/2 {2}, top Peer 3/3 {3}, top Forest, top Norin the Wary");
        Say(game, "", pick);
        Begin(game, Step.End);
        Shows(game, after);
        if (pick == "no") return;
        Assert.Equal("Forest,Norin the Wary,Peer", Bottoms(game, 3));
    }

    [Theory]
    [InlineData("{4}{G}{G}{G}", "yes", "Ox field", true)]
    [InlineData("{4}{G}{G}{G}", "no", "Forest top", false)]
    [InlineData("{3}{G}{G}", "yes", "Forest top", false)]
    public void Thicket_Elemental_kicked_finds_a_creature(string mana, string wants, string after, bool shuffled)
    {
        var game = Start();
        Lay(game, "top Elk 1/1, top Ox 2/2, top Rune is Instant, top Forest");
        var times = game.Log.OfType<LibraryShuffled>().Count();
        if (wants == "no") Say(game, "reveal", "no");
        As(game, "Thicket Elemental", mana);
        if (after == "Forest top") Assert.Equal("Forest,Rune,Ox", Tops(game, 3)); else Shows(game, after + "; Rune " + AsItIs(game, "Rune within").Split(' ')[1]);
        Assert.Equal((shuffled, 0), (game.Log.OfType<LibraryShuffled>().Count() > times, Buried(game)));
        if (shuffled) Assert.Equal(Zone.Library, In(game, Id(game, "Rune")));
    }

    [Theory]
    [InlineData("yes", "Gold,Green,Lime", "Foe,Forest")]
    [InlineData("no", "", "Foe,Forest,Gold,Green,Lime")]
    public void Crosis_the_Purger_strips_a_color_from_a_hand(string pays, string discarded, string kept)
    {
        var game = Start(new Do(says: "green"));
        var it = Play(game, "Crosis, the Purger", "{3}{U}{B}{R}");
        Assert.Equal("6/6 Flying", Is(game, it));
        Lay(game, "their hand Foe 1/1 red, their hand Green 1/1 green, their hand Lime is Sorcery {G}, their hand Gold 1/1 gold, their hand Forest, 3 Swamp");
        if (pays == "no") Say(game, "{B}", "no");
        Fight(game, [it]);
        Assert.Equal((discarded, kept, 14), (GraveOf(game, P1), HandOf(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Slicer_Hired_Muscle_works_for_an_opponent_for_a_turn()
    {
        var game = Start(new Do("P1|Slicer, Hired Muscle"), new Do("P0"));
        var it = Play(game, "Slicer, Hired Muscle // Slicer, High-Speed Antagonist", "{4}{R}");
        Assert.Equal("3/4 DoubleStrike,Haste", Is(game, it));
        Put(game, "Goblin Bombardment", P1);
        game.Emit(new Tapped(it));
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.Equal((P1, false), (game.State.Object(it).Controller, Tapped(game, it)));
        Assert.False(Offered(game, Id(game, "Goblin Bombardment"), by: P1));
        Mine(game, 0, 1);
        // Goaded: it attacks though P1 names no attacker.
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal("Slicer, Hired Muscle", Attackers(game).Split(" // ")[0]);
        Strike(game);
        Assert.Equal(14, Life(game));
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Main1);
        Assert.Equal((P0, "Slicer, Hired Muscle"), (game.State.Object(it).Controller, Called(game, it)));
        Put(game, "Goblin Bombardment");
        Pay(game, game.State.Battlefield.Single(x => x.Card.Name == "Goblin Bombardment" && x.Controller == P0).Id);
        Assert.NotEqual(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Slicer_Hired_Muscle_kept_at_home_converts_and_converts_back_after_a_hit()
    {
        var game = Start(new Do(), new Do());
        var it = Play(game, "Slicer, Hired Muscle // Slicer, High-Speed Antagonist", "{4}{R}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Slicer, Hired Muscle", Called(game, it));
        Say(game, "", "no");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("Slicer, High-Speed Antagonist", P0, "Red Artifact Vehicle"), (Called(game, it), game.State.Object(it).Controller, Looks(game, it)));
        Turn(game, P0);
        Assert.Equal(("3/2 Red Artifact Creature Vehicle", "FirstStrike,Haste,LivingMetal"), (Looks(game, it), Kw(game, it)));
        Declare(game, it);
        Blocks(game);
        Go(game, Step.CombatDamage);
        Assert.Equal((17, "Slicer, High-Speed Antagonist"), (Life(game, P1), Called(game, it)));
        Go(game, Step.EndCombat);
        Assert.Equal("Slicer, Hired Muscle", Called(game, it));
    }

    [Fact]
    public void Slicer_Hired_Muscle_is_cast_converted_for_less()
    {
        var game = Start();
        var it = Way(game, "Slicer, Hired Muscle // Slicer, High-Speed Antagonist", "{2}{R}", "converted");
        Assert.Equal(("Slicer, High-Speed Antagonist", 5), (Called(game, it), game.State.Object(it).ManaValue));
    }

    [Theory]
    [InlineData(false, false, "", 18)]
    [InlineData(true, false, "Ydwen Efreet", 20)]
    [InlineData(false, true, "Helper", 20)]
    public void Ydwen_Efreet_may_lose_its_nerve_as_it_blocks(bool won, bool helped, string blocking, int life)
    {
        var game = Start();
        var it = As(game, "Ydwen Efreet", "{R}{R}{R}");
        var ids = Lay(game, "their Foe 2/2, their Raider 2/2, Helper 0/9");
        Assert.Equal("3/6", PT(game, it));
        Turn(game, P1);
        Declare(game, ids[0]);
        Toss(game, won);
        Assert.Equal(blocking, Blocks(game, helped ? [(it, ids[0]), (ids[2], ids[0])] : [(it, ids[0])]));
        Strike(game);
        Assert.Equal((life, won ? Zone.Graveyard : Zone.Battlefield), (Life(game), In(game, ids[0])));
        // A second combat this turn, and the next turn.
        Declare(game, ids[1]);
        Toss(game, true);
        Assert.Equal(won ? "Ydwen Efreet" : "", Blocks(game, (it, ids[1])));
        game.Emit(new CombatEnded());
        if (won) return;
        Turn(game, P0);
        Turn(game, P1);
        game.Emit(new Untapped(ids[1]));
        Declare(game, ids[1]);
        Toss(game, true);
        Assert.Equal("Ydwen Efreet", Blocks(game, (it, ids[1])));
    }

    [Theory]
    [InlineData("yes", 14)]
    [InlineData("no", 17)]
    public void Ulalek_Fused_Atrocity_copies_every_spell_and_ability_you_control(string pays, int life)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = As(game, "Ulalek, Fused Atrocity", "{W}{U}{C}{R}{G}");
        Assert.Equal("2/5 Colorless Creature Eldrazi", Looks(game, it));
        Lay(game, "Prodigal Sorcerer, 2 Wastes, their casts Shock");
        As(game, "Shock", "{R}", settle: false);
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}", settle: false);
        As(game, Of("Chant", "Instant Kindred", "Eldrazi"), "{1}", settle: false);
        Settle(game, pays == "yes" ? "P1" : "no");
        // (Their Shock isn't copied.)
        Assert.Equal((18, life), (Life(game), Life(game, P1)));
        Assert.Equal(pays == "yes" ? 2 : 0, game.State.Battlefield.Count(x => x.Card.Name == "Wastes" && x.Tapped));
    }

    [Fact]
    public void Ulalek_Fused_Atrocity_makes_a_token_of_a_copied_Eldrazi_and_ignores_other_spells()
    {
        var game = Start();
        Assert.False(For(game, Held(game, "Ulalek, Fused Atrocity"), "{R}{R}{R}{R}{R}"));
        As(game, "Ulalek, Fused Atrocity", "{W}{U}{B}{R}{G}");
        Lay(game, "4 Wastes");
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal(1, On(game, "Ox"));
        As(game, Body("Husk", 3, 3, "Eldrazi"), "{1}{G}");
        Assert.Equal((2, 1, 2), (On(game, "Husk"), Tokens(game).Count, game.State.Battlefield.Count(x => x.Card.Name == "Wastes" && x.Tapped)));
    }

    [Theory]
    [InlineData("yes", 16, 2)]
    [InlineData("no", 18, 1)]
    public void Verrak_Warped_Sengir_pays_the_life_again_for_a_copy(string pays, int life, int drawn)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Verrak, Warped Sengir", "{1}{W}{B}");
        Assert.Equal("2/2 Deathtouch,Flying,Lifelink", Is(game, it));
        Lay(game, "Arguel's Blood Fast // Temple of Aclazotz, Prodigal Sorcerer");
        Say(game, "", pays);
        Pay(game, Id(game, "Arguel's Blood Fast"), "{1}{B}");
        Assert.Equal((life, drawn), (Life(game), Hand(game)));
        Hush(game);
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}");
        Assert.Equal((life, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Verrak_Warped_Sengir_aims_the_copy_elsewhere()
    {
        var game = Start(new Do("Foe"));
        Play(game, "Verrak, Warped Sengir", "{1}{W}{B}");
        Lay(game, "Unspeakable Symbol, their Foe 2/2, Mine 2/2");
        Pay(game, Id(game, "Unspeakable Symbol"), settle: false);
        Settle(game, "Mine");
        Shows(game, "life 14; Foe x1; Mine x1");
    }

    [Theory]
    [InlineData("Foe", 19, 1, true)]
    [InlineData("no", 19, 0, false)]
    public void Battlemages_Bracers_copy_what_their_bearer_does(string pick, int life, int damage, bool paid)
    {
        var game = Start(new Do("P1|Prodigal Sorcerer"));
        var it = Play(game, "Battlemage's Bracers", "{2}{R}");
        Lay(game, "Prodigal Sorcerer, Rootwater Hunter, their Foe 1/9");
        var bearer = Id(game, "Prodigal Sorcerer");
        Assert.False(Has(game, bearer, "Haste"));
        Pay(game, it, "{2}", "equip");
        Assert.Equal((bearer, true), (On(game, it), Has(game, bearer, "Haste")));
        Lay(game, "2 Mountain");
        Pay(game, bearer, "{T}", settle: false);
        Settle(game, pick);
        Assert.Equal((life, damage, paid ? 1 : 0), (Life(game, P1), Damage(game, Id(game, "Foe")), game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped)));
        Pay(game, Id(game, "Rootwater Hunter"), "{T}");
        Assert.Equal((life - 1, damage), (Life(game, P1), Damage(game, Id(game, "Foe"))));
    }

    [Theory]
    [InlineData("Rings of Brighthearth", "{3}", "Goblin Bombardment", "", "2 Mountain", "Foe", 1)]
    [InlineData("Rings of Brighthearth", "{3}", "Prodigal Sorcerer", "{T}", "2 Forest", "Foe", 1)]
    [InlineData("Rings of Brighthearth", "{3}", "Prodigal Sorcerer", "{T}", "1 Mountain", "Foe", 0)]
    [InlineData("Rings of Brighthearth", "{3}", "Prodigal Sorcerer", "{T}", "2 Mountain", "no", 0)]
    [InlineData("Kurkesh, Onakke Ancient", "{2}{R}{R}", "Rod of Ruin", "{3}{T}", "1 Mountain", "Foe", 1)]
    [InlineData("Kurkesh, Onakke Ancient", "{2}{R}{R}", "Rod of Ruin", "{3}{T}", "1 Forest", "Foe", 0)]
    [InlineData("Kurkesh, Onakke Ancient", "{2}{R}{R}", "Prodigal Sorcerer", "{T}", "1 Mountain", "Foe", 0)]
    public void Rings_of_Brighthearth_and_Kurkesh_copy_an_ability_for_mana(string name, string mana, string source, string cost, string lands, string pick, int copies)
    {
        var game = Start(new Do("P1"));
        Play(game, name, mana);
        Lay(game, $"{source}, Fodder 1/1, their Foe 1/9");
        Pay(game, Id(game, source), cost, settle: false);
        Say(game, "", pick);
        foreach (var land in Lay(game, lands)) Assert.False(Tapped(game, land));
        Settle(game);
        Assert.Equal((19, copies), (Life(game, P1), Damage(game, Id(game, "Foe"))));
        Assert.Equal(copies == 0 ? 0 : int.Parse(lands[..1]), game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped));
    }

    [Theory]
    [InlineData("Chandra, Novice Pyromancer", "[-2]", "Foe", 18, 2, 3)]
    [InlineData("Chandra, Flamecaller", "[-X]", "yes", 20, 4, 2)]
    [InlineData("Jace, the Mind Sculptor", "[-1]", "yes", 20, 0, 2)]
    public void Chandras_Regulator_copies_the_loyalty_abilities_of_a_Chandra(string walker, string label, string pick, int life, int damage, int loyalty)
    {
        var game = Start(new Do("P1|Foe", number: 2));
        Play(game, "Chandra's Regulator", "{1}{R}");
        var it = Put(game, walker);
        Lay(game, "their Foe 1/9, Mountain");
        Loyal(game, it, label, settle: false);
        Settle(game, pick);
        Assert.Equal((life, walker[0] == 'J' ? 0 : damage, loyalty, walker[0] != 'J'),
            (Life(game, P1), In(game, Id(game, "Foe")) == Zone.Battlefield ? Damage(game, Id(game, "Foe")) : 0, Loyalty(game, it), Tapped(game, Id(game, "Mountain"))));
    }

    [Theory]
    [InlineData("Mountain", true)]
    [InlineData("Stomping Ground", true)]
    [InlineData("Shock", true)]
    [InlineData("Forest", false)]
    [InlineData("Opt", false)]
    public void Chandras_Regulator_discards_a_Mountain_or_a_red_card_to_draw(string card, bool may)
    {
        var game = Start();
        var it = Play(game, "Chandra's Regulator", "{1}{R}");
        var held = Held(game, card);
        Assert.Equal(may, Offered(game, it, "{1}"));
        if (!may) return;
        Pay(game, it, "{1}{T}");
        Assert.Equal(("Forest", Zone.Graveyard), (HandOf(game), In(game, held)));
    }

    [Fact]
    public void Verazol_the_Split_Current_spends_counters_to_copy_kicked_spells()
    {
        var game = Start(new Do("P1"));
        var it = As(game, "Verazol, the Split Current", "{3}{G}{U}");
        Lay(game, "their Foe 1/9");
        Assert.Equal(("5/5", 5), (PT(game, it), Counters(game, it)));
        As(game, "Burst Lightning", "{4}{R}", settle: false);
        Settle(game, "Foe");
        Assert.Equal((3, 16, 4), (Counters(game, it), Life(game, P1), Damage(game, Id(game, "Foe"))));
        As(game, "Burst Lightning", "{R}");
        Assert.Equal((3, 14), (Counters(game, it), Life(game, P1)));
        As(game, "Kavu Titan", "{3}{G}{G}");
        Assert.Equal((1, 2, "5/5,5/5"), (Counters(game, it), On(game, "Kavu Titan"), string.Join(",", game.State.Battlefield.Where(x => x.Card.Name == "Kavu Titan").Select(x => PT(game, x.Id)))));
        // One counter isn't two.
        As(game, "Burst Lightning", "{4}{R}");
        Assert.Equal((1, 10), (Counters(game, it), Life(game, P1)));
        Assert.Equal(Zone.Graveyard, In(game, Come(game, Named("Verazol, the Split Current"))));
    }

    [Theory]
    [InlineData(2, "Foe", 2, 3)]
    [InlineData(2, "no", 0, 0)]
    [InlineData(1, "Foe", 0, 0)]
    public void Aziza_Mage_Tower_Captain_taps_three_to_copy_a_spell(int others, string pick, int damage, int tapped)
    {
        var game = Start(new Do("P1"));
        Play(game, "Aziza, Mage Tower Captain", "{R}{W}");
        Lay(game, $"{others} Mine 1/1, their Foe 1/9, Stone is Artifact");
        As(game, "Shock", "{R}", settle: false);
        if (pick == "Foe") Say(game, "target", "Foe"); else Say(game, "", "no");
        Settle(game);
        Assert.Equal((18, damage, tapped), (Life(game, P1), Damage(game, Id(game, "Foe")), game.State.Battlefield.Count(x => x.Tapped)));
        Hush(game);
        As(game, Body("Late"), "{1}{G}");
        Assert.Equal(1, On(game, "Late"));
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("no")]
    public void God_Pharaohs_Gift_raises_a_Zombie_four_four(string wants)
    {
        var game = Start();
        Play(game, "God-Pharaoh's Gift", "{7}");
        Lay(game, "grave Llanowar Elves, grave Rune is Instant");
        Say(game, "", wants);
        Go(game, Step.BeginCombat);
        if (wants == "no")
        {
            Shows(game, "Llanowar Elves grave; tokens 0");
            return;
        }
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Llanowar Elves", "4/4 Black Creature Zombie", "Haste", 1, "G"), (Called(game, token), Looks(game, token), Kw(game, token), game.State.Object(token).ManaValue, TapsFor(game, token)));
        Assert.Equal("Llanowar Elves", ExileOf(game));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("", 1), (Kw(game, token), Tokens(game).Count));
    }

    [Theory]
    [InlineData(3, "field", 1, 2, 0)]
    [InlineData(1, "grave", 2, 0, 1)]
    public void Egon_God_of_Death_exiles_two_cards_or_goes(int cards, string where, int buried, int exiled, int drawn)
    {
        var game = Start();
        var it = Play(game, "Egon, God of Death // Throne of Death", "{2}{B}");
        Assert.Equal("6/6 Deathtouch", Is(game, it));
        Lay(game, $"{cards} grave Rune is Instant");
        Begin(game, Step.Upkeep, P1);
        Shows(game, "Egon, God of Death field");
        Begin(game, Step.Upkeep);
        Shows(game, "Egon, God of Death " + where);
        Assert.Equal((buried, exiled, drawn), (Buried(game), game.P0().Exile.Count, Hand(game)));
    }

    [Fact]
    public void Throne_of_Death_mills_and_trades_creature_cards_for_cards()
    {
        var game = Start();
        var it = Back(game, Held(game, "Egon, God of Death // Throne of Death"), "{B}");
        Assert.Equal("Black Artifact", Looks(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal("Forest", GraveOf(game));
        Assert.False(Offered(game, it, "{2}{B}"));
        Lay(game, "grave Corpse 1/1");
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal(("Corpse", "Forest", "Forest"), (ExileOf(game), GraveOf(game), HandOf(game)));
    }

    [Fact]
    public void Azor_the_Lawbringer_silences_an_opponent_for_a_turn()
    {
        var game = Start();
        Assert.Equal("6/6 Flying", Is(game, Play(game, "Azor, the Lawbringer", "{2}{W}{W}{U}{U}")));
        var (trick, ox) = (Held(game, Trick("{1}", "Instant"), P1), Held(game, Body("Ox"), P1));
        Assert.True(CanCast(game, trick, P1));
        Turn(game, P1);
        Assert.Equal((false, true), (CanCast(game, trick, P1), CanCast(game, ox, P1)));
        Turn(game, P0);
        Assert.True(CanCast(game, trick, P1));
        Turn(game, P1);
        Assert.True(CanCast(game, trick, P1));
    }

    [Theory]
    [InlineData("yes", 23, 3, 6)]
    [InlineData("no", 20, 0, 0)]
    public void Azor_the_Lawbringer_turns_mana_into_life_and_cards(string pays, int life, int drawn, int tapped)
    {
        var game = Start(new Do(number: 3));
        var it = Play(game, "Azor, the Lawbringer", "{2}{W}{W}{U}{U}");
        Lay(game, "2 Island, Plains, 4 Forest");
        if (pays == "no") Say(game, "", "no");
        Declare(game, it);
        Assert.Equal((life, drawn, tapped), (Life(game), Hand(game), game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped)));
    }

    [Theory]
    [InlineData("{1}{U}{R}", false, true)]
    [InlineData("{1}{R}{R}", true, false)]
    [InlineData("{1}{G}{R}", false, false)]
    public void Yasova_Dragonclaw_takes_a_weaker_creature_for_a_turn(string mana, bool grown, bool taken)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Yasova Dragonclaw", "{2}{G}");
        Assert.Equal("4/2 Trample", Is(game, it));
        var foe = Lay(game, "their tapped Foe 3/3, their Big 4/4, Mine 1/1")[0];
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.CheckStateAndTriggers();
        if (grown) game.Emit(new CountersChanged(foe, "+1/+1", 1));
        Pool(game, mana);
        Settle(game);
        Assert.Equal("Foe", Offer(game));
        Assert.Equal((taken ? P0 : P1, !taken, taken), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste")));
        Turn(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData("yes", 3)]
    [InlineData("yes", 2)]
    [InlineData("no", 3)]
    public void Rohgahh_of_Kher_Keep_is_lost_with_his_Kobolds_unless_paid(string pays, int lands)
    {
        var game = Start();
        var it = Play(game, "Rohgahh of Kher Keep", "{2}{B}{B}{R}{R}");
        var kobolds = Body("Kobolds of Kher Keep", 0, 1, "Kobold", "{0}");
        ObjectId[] ids = [Put(game, kobolds, P0), Put(game, kobolds, P0), Put(game, kobolds, P1), .. Lay(game, $"Mine 1/1, {lands} Mountain")];
        Assert.Equal("5/5 2/3 2/3 0/1 1/1", PTs(game, it, ids[0], ids[1], ids[2], ids[3]));
        Say(game, "", pays);
        Begin(game, Step.Upkeep);
        var kept = pays == "yes" && lands == 3;
        Assert.Equal(kept ? "UUUUU" : "TTTTU", Turned(game, it, ids[0], ids[1], ids[2], ids[3]));
        Assert.Equal(kept ? "P0P0P0P1P0" : "P1P1P1P1P0", string.Concat(new[] { it, ids[0], ids[1], ids[2], ids[3] }.Select(x => "P" + game.State.Object(x).Controller.Value)));
        Assert.Equal(kept ? "5/5 2/3 2/3 0/1 1/1" : "5/5 2/3 2/3 2/3 1/1", PTs(game, it, ids[0], ids[1], ids[2], ids[3]));
        Assert.Equal(kept ? 3 : 0, game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped));
    }

    [Theory]
    [InlineData("{1}{G}", "yes", false, "field", 2)]
    [InlineData("{1}{G}", "no", false, "grave", 4)]
    [InlineData("{4}{G}", "yes", false, "grave", 4)]
    [InlineData("{1}{G}", "yes", true, "field", 0)]
    public void Volatile_Stormdrake_is_swapped_for_a_creature_to_be_paid_for(string cost, string pays, bool gone, string where, int energy)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: cost);
        var it = Play(game, "Volatile Stormdrake", "{1}{U}", settle: false);
        ResolveTop(game);
        if (gone) game.MoveToZone(it, Zone.Hand);
        if (pays == "no") Say(game, "", "no");
        Settle(game);
        Shows(game, "Foe " + where);
        Assert.Equal((energy, gone ? P0 : P1), (Energy(game), game.State.Object(it).Controller));
        if (where == "field") Assert.Equal(gone ? P1 : P0, game.State.Object(foe).Controller);
        Turn(game, P1);
        Assert.Equal(gone ? P0 : P1, game.State.Object(it).Controller);
    }

    [Fact]
    public void Volatile_Stormdrake_is_no_target_of_their_abilities()
    {
        var game = Start(second: new Do("Volatile Stormdrake|P0"));
        var it = Put(game, "Volatile Stormdrake");
        Settle(game);
        Assert.True(Has(game, it, "Flying"));
        Lay(game, "their Prodigal Sorcerer");
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}", by: P1);
        Assert.DoesNotContain("Volatile", Offer(game, who: P1));
        As(game, "Shock", "{R}", by: P1);
        Shows(game, "life 19; Volatile Stormdrake grave");
    }

    [Fact]
    public void Spider_Verse_copies_one_spell_a_turn_cast_from_elsewhere()
    {
        var game = Start(new Do("P1"));
        Play(game, "Spider-Verse", "{3}{R}{R}");
        var ids = Lay(game, "grave Firebolt, grave Firebolt, their Foe 1/9");
        As(game, "Firebolt", "{R}");
        Assert.Equal(18, Life(game, P1));
        As(game, ids[0], "{4}{R}", settle: false);
        Settle(game, "Foe");
        Assert.Equal((16, 2), (Life(game, P1), Damage(game, ids[2])));
        As(game, ids[1], "{4}{R}", settle: false);
        Settle(game, "Foe");
        Assert.Equal((14, 2), (Life(game, P1), Damage(game, ids[2])));
    }

    [Fact]
    public void Spider_Verse_gives_a_copied_permanent_spell_haste_and_lets_Spiders_be_legion()
    {
        var game = Start();
        Play(game, "Spider-Verse", "{3}{R}{R}");
        var it = Lay(game, "Zed 1/1 Zombie, grave Gravecrawler")[1];
        As(game, it, "{B}");
        var token = Tokens(game).Single();
        Assert.Equal(("Gravecrawler", true, false), (token.Card.Name, Has(game, token.Id, "Haste"), Has(game, it, "Haste")));
        foreach (var name in new[] { "Shelob, Child of Ungoliant", "Norin the Wary" })
        {
            Put(game, name);
            Put(game, name);
        }
        Settle(game);
        Assert.Equal((2, 1), (On(game, "Shelob, Child of Ungoliant"), On(game, "Norin the Wary")));
    }

    [Theory]
    [InlineData(2, "yes", "Bat,Strefan, Maurer Progenitor")]
    [InlineData(2, "no", "Strefan, Maurer Progenitor")]
    [InlineData(1, "yes", "Strefan, Maurer Progenitor")]
    public void Strefan_Maurer_Progenitor_spends_Blood_to_bring_a_Vampire(int losers, string pays, string attacking)
    {
        var game = Start();
        var it = Play(game, "Strefan, Maurer Progenitor", "{2}{B}{R}");
        Assert.Equal("3/2 Flying", Is(game, it));
        Gain(game, -1, P1);
        Gain(game, 5, P1);
        if (losers == 2) Gain(game, -1);
        Begin(game, Step.End);
        Assert.Equal((losers, losers), (Tokens(game).Count, On(game, "Blood")));
        Lay(game, "hand Bat 1/1 Vampire, hand Ox 2/2");
        Say(game, "", pays);
        Declare(game, it);
        Assert.Equal((attacking, losers == 2 && pays == "yes" ? 0 : losers), (Attackers(game), On(game, "Blood")));
        if (!attacking.StartsWith("Bat")) return;
        var bat = Id(game, "Bat");
        Assert.Equal((true, true), (Tapped(game, bat), Has(game, bat, "Indestructible")));
        Turn(game, P1);
        Assert.False(Has(game, bat, "Indestructible"));
    }

    [Fact]
    public void Valentin_Dean_of_the_Vein_exiles_the_fallen_and_breeds_Pests()
    {
        var game = Start();
        var it = Play(game, "Valentin, Dean of the Vein // Lisette, Dean of the Root", "{B}");
        Assert.Equal("1/1 Lifelink,Menace", Is(game, it));
        Lay(game, "their Foe 2/2, their Later 2/2, Mine 2/2, 3 Swamp");
        Dies(game, Id(game, "Mine"));
        Dies(game, Put(game, Body("Copy") with { IsToken = true }, P1));
        Shows(game, "Mine grave; tokens 0");
        Dies(game, Id(game, "Foe"));
        var pest = Tokens(game).Single().Id;
        Assert.Equal("1/1 Black Green Creature Pest", Looks(game, pest));
        Shows(game, "Foe exile; life 20");
        // (Only one land is left.)
        Dies(game, Id(game, "Later"));
        Shows(game, "Later exile; tokens 1");
        Dies(game, pest);
        Shows(game, "life 21");
    }

    [Theory]
    [InlineData("yes", "Mine x1; Mine +Trample; Foe x0; Lisette, Dean of the Root x1")]
    [InlineData("no", "Mine x0; Mine -Trample")]
    public void Lisette_Dean_of_the_Root_grows_everything_as_you_gain_life(string pays, string after)
    {
        var game = Start();
        var it = Back(game, Held(game, "Valentin, Dean of the Vein // Lisette, Dean of the Root"), "{2}{G}{G}");
        Assert.Equal("4/4 Green Creature Druid Human", Looks(game, it));
        Lay(game, "Mine 2/2, their Foe 2/2, Forest");
        Say(game, "", pays);
        Gain(game, 1, P1);
        Shows(game, "Mine x0");
        Gain(game, 3);
        Shows(game, after);
        Turn(game, P1);
        Shows(game, "Mine -Trample; Mine x" + (pays == "yes" ? 1 : 0));
    }

    [Theory]
    [InlineData("{3}", "Foe tapped")]
    [InlineData("{2}", "Foe untapped")]
    public void Marooned_strands_a_creature(string mana, string after)
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 2/2, their tapped Other 2/2, their Hill is Enchantment, their Stone is Artifact");
        Play(game, "Marooned", "{U}", settle: false);
        Assert.Equal("Foe,Other,Stone", Offer(game));
        Pool(game, mana);
        Settle(game);
        Shows(game, after);
        game.Emit(new Tapped(Id(game, "Foe")));
        Turn(game, P1, Step.Untap);
        Shows(game, "Foe tapped; Other untapped");
    }

    [Theory]
    [InlineData("Stone", "untapped")]
    [InlineData("Charm", "untapped")]
    [InlineData("Copy", "untapped")]
    [InlineData("no", "tapped")]
    public void Devouring_Sugarmaw_must_be_fed(string food, string after)
    {
        var game = Start();
        var it = Play(game, "Devouring Sugarmaw // Have for Dinner", "{2}{B}{B}");
        Assert.Equal("6/6 Menace,Trample", Is(game, it));
        Lay(game, "Stone is Artifact, Charm is Enchantment, Ox 2/2");
        Put(game, Body("Copy") with { IsToken = true }, P0);
        Say(game, "", food);
        Begin(game, Step.Upkeep);
        Shows(game, "Devouring Sugarmaw " + after + "; Ox field");
        if (food != "no") Assert.Equal((0, "Charm,Copy,Stone"), (On(game, food), Offer(game)));
    }

    [Fact]
    public void Have_for_Dinner_makes_a_Human_and_a_Food_and_then_the_Horror()
    {
        var game = Start();
        var it = Back(game, Held(game, "Devouring Sugarmaw // Have for Dinner"), "{1}{W}");
        Assert.Equal(("1/1 White Creature Human, Colorless Artifact Food", Zone.Exile), (Made(game), In(game, it)));
        As(game, it, "{2}{B}{B}");
        Assert.Equal((Zone.Battlefield, "6/6"), (In(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(3, "yes", "Barracks of the Thousand")]
    [InlineData(2, "yes", "Thousand Moons Smithy")]
    [InlineData(3, "no", "Thousand Moons Smithy")]
    public void Thousand_Moons_Smithy_becomes_a_Barracks_by_the_work_of_five(int others, string taps, string name)
    {
        var game = Start();
        var it = Play(game, "Thousand Moons Smithy // Barracks of the Thousand", "{2}{W}{W}");
        var gnome = Tokens(game).Single().Id;
        Assert.Equal("2/2 White Artifact Creature Gnome Soldier", Looks(game, gnome));
        Lay(game, $"{others} Mine 1/1, Charm is Enchantment, their Foe 1/1");
        Assert.Equal($"{2 + others}/{2 + others}", PT(game, gnome));
        Say(game, "", taps);
        Begin(game, Step.Main1);
        Assert.Equal((name, name[0] == 'B' ? 5 : 0), (Called(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Barracks_of_the_Thousand_musters_a_Gnome_for_a_creature_cast_with_its_mana()
    {
        var game = Start();
        var it = Play(game, "Thousand Moons Smithy // Barracks of the Thousand", "{2}{W}{W}");
        Lay(game, "3 Mine 1/1");
        Begin(game, Step.Main1);
        Assert.Equal(("Colorless Artifact Land", "W"), (Looks(game, it), TapsFor(game, it)));
        As(game, Body("Ox", cost: "{W}"), "{W}");
        Assert.Single(Tokens(game));
        game.Emit(new Untapped(it));
        Pool(game, "");
        As(game, Body("Elk", cost: "{W}"), "");
        // Barracks, two Gnomes, three of mine, Ox and Elk.
        Assert.Equal((true, 2, "8/8"), (Tapped(game, it), Tokens(game).Count, PT(game, Tokens(game)[1].Id)));
        game.Emit(new Untapped(it));
        As(game, Trick("{W}"), "");
        Assert.Equal((true, 2), (Tapped(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Ox", false, "Ox")]
    [InlineData("no", true, "")]
    public void Forsaken_City_untaps_only_for_a_card_from_hand(string pick, bool tapped, string exiled)
    {
        var game = Start();
        var it = PlayLand(game, "Forsaken City");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Tapped(it));
        Lay(game, "hand Ox 2/2, hand Elk 1/1");
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        Say(game, "", pick);
        Go(game, Step.Upkeep);
        Assert.Equal((tapped, exiled), (Tapped(game, it), ExileOf(game)));
    }

    [Theory]
    [InlineData(3, "yes", "Foe")]
    [InlineData(3, "no", "")]
    [InlineData(2, "yes", "")]
    public void Overencumbered_makes_an_opponent_pay_for_their_artifacts_to_attack(int lands, string pays, string attacking)
    {
        var game = Start(new Do("P1"));
        Lay(game, $"their Foe 2/2, their {lands} Plains, Mine 2/2");
        Play(game, "Overencumbered", "{1}{W}");
        Assert.Equal("Colorless Artifact Clue, Colorless Artifact Food, Colorless Artifact Junk", Made(game, P1));
        Say(game, "", "no", P1);
        Assert.Equal("Mine", Declare(game, Id(game, "Mine")));
        Hush(game);
        Turn(game, P1);
        Say(game, "", pays, P1);
        Assert.Equal(attacking, Declare(game, Id(game, "Foe")));
        Assert.Equal(attacking == "" ? 0 : 3, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped));
        // (Only this combat.)
        if (pays == "no")
        {
            Go(game, Step.EndCombat);
            game.Emit(new CombatEnded());
            Say(game, "", "yes", P1);
            Assert.Equal("Foe", Declare(game, Id(game, "Foe")));
        }
    }

    [Theory]
    [InlineData("yes", "Island", 19, true)]
    [InlineData("no", "Island", 17, false)]
    [InlineData("yes", "Forest", 17, false)]
    public void Mtenda_Lion_can_be_soothed_by_the_defender(string pays, string land, int life, bool paid)
    {
        var game = Start();
        var it = Play(game, "Mtenda Lion", "{G}");
        var mine = Lay(game, $"Mine 1/1, their {land}, Island")[0];
        Say(game, "", pays, P1);
        Fight(game, [it, mine]);
        Assert.Equal((life, paid, false), (Life(game, P1), Tapped(game, game.State.Battlefield.First(x => x.Controller == P1).Id), Tapped(game, game.State.Battlefield.Last(x => x.Card.Name == "Island").Id)));
    }

    [Theory]
    [InlineData("yes", "yes", 18, 6, 0)]
    [InlineData("yes", "no", 20, 7, 0)]
    [InlineData("no", "yes", 20, 3, 2)]
    public void Kuroki_Thief_of_Talents_casts_from_the_hand_of_who_drew(string draws, string casts, int life, int hand, int counters)
    {
        var game = Start(new Do("P1|Shock"));
        var it = Play(game, "Kuroki, Thief of Talents", "{4}{B}");
        Assert.Equal("4/4 Menace", Is(game, it));
        var shock = Lay(game, "their hand Shock, their hand Plains, their hand Plains")[0];
        Say(game, "", draws, P1);
        if (casts == "no") Say(game, "cast", "no");
        Begin(game, Step.End);
        Assert.Equal((life, hand, counters), (Life(game, P1), Hand(game, P1), Counters(game, it)));
        Assert.Equal((draws, casts) == ("yes", "yes") ? "Graveyard" : "Hand", In(game, shock).ToString());
    }

    [Theory]
    [InlineData("no", 17, 13, 0)]
    [InlineData("yes", 20, 20, 2)]
    public void Palantir_of_Orthanc_gives_a_card_or_hurts(string lets, int first, int second, int drawn)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Palantír of Orthanc", "{3}");
        Deck(game, "Ox:3 Elk:4 Forest Cow:5");
        Say(game, "", lets, P1);
        Begin(game, Step.End);
        Assert.Equal((first, 1, "2"), (Life(game, P1), Counters(game, it, "influence"), Scried(game)));
        Begin(game, Step.End);
        Assert.Equal((second, 2, drawn, lets == "no" ? 3 : 0), (Life(game, P1), Counters(game, it, "influence"), Hand(game), Buried(game)));
    }

    [Fact]
    public void Palantir_of_Orthanc_needs_its_target()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Palantír of Orthanc", "{3}");
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Put(game, "Leyline of Sanctity", P1);
        game.ResolveStack();
        Assert.Equal((0, "", 20), (Counters(game, it, "influence"), Scried(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("their Foe 5/2, Mine 3/3, Big 4/4", "", "Foe grave; Mine d0; Big d0")]
    [InlineData("their Foe 5/3, Mine 3/3, Big 4/4", "Mine", "Foe d0; Mine d2; Big d0")]
    [InlineData("their Foe 5/3, Mine 3/3, Big 4/4", "Foe", "Foe d2; Mine d0; Big d0")]
    [InlineData("their grown Foe 1/2, Mine 3/3, grown Big 1/1", "", "Foe d0; Mine d0; Big grave")]
    public void Purging_Scythe_reaps_the_least_tough(string board, string pick, string after)
    {
        var game = Start();
        Play(game, "Purging Scythe", "{5}");
        Lay(game, board);
        if (pick != "") Say(game, "", pick);
        Begin(game, Step.Upkeep, P1);
        Assert.All(game.State.Battlefield, x => Assert.Equal(0, x.Damage));
        Begin(game, Step.Upkeep);
        Shows(game, after);
        if (pick != "") Assert.Equal("Foe,Mine", Offer(game));
    }

    [Theory]
    [InlineData("red", "green", "Giant Growth,Shock")]
    [InlineData("blue", "black", "Doom Blade,Unsummon")]
    [InlineData("red", "red", "Shock")]
    [InlineData("black", "black", "Doom Blade")]
    public void Council_Guardian_is_safe_from_the_colors_voted_for(string mine, string theirs, string safe)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var it = Play(game, "Council Guardian", "{5}{W}");
        Assert.Equal(("5/5", $"{mine},{theirs}"), (PT(game, it), string.Join(",", game.Log.OfType<VotesCast>().Single().Votes.Select(x => x.Choice))));
        List<string> cannot = [];
        foreach (var (spell, mana) in new[] { ("Doom Blade", "{1}{B}"), ("Giant Growth", "{G}"), ("Shock", "{R}"), ("Unsummon", "{U}") })
        {
            Lay(game, "their Dummy 1/9");
            Say(game, "", "Dummy", P1);
            As(game, spell, mana, by: P1);
            if (!Offer(game, who: P1).Split(',').Contains("Council Guardian")) cannot.Add(spell);
        }
        Assert.Equal(safe, string.Join(",", cannot));
    }

    [Theory]
    [InlineData("Ox", 1, "Foe hand")]
    [InlineData("Forest", 0, "Foe hand")]
    public void Psychic_Pickpocket_connives_and_returns_a_permanent(string discards, int counters, string after)
    {
        var game = Start();
        Lay(game, "hand Ox 2/2, their Foe 2/2, their Plains, their Charm is Enchantment");
        Say(game, "", discards + "|Foe");
        var it = Play(game, "Psychic Pickpocket", "{4}{U}");
        Assert.Equal((counters, discards, 1), (Counters(game, it), GraveOf(game), Hand(game)));
        Shows(game, after);
        Assert.Equal("Charm,Foe,Psychic Pickpocket", Offer(game));
    }

    [Fact]
    public void Psychic_Pickpocket_may_return_nothing()
    {
        var game = Start();
        Lay(game, "hand Ox 2/2, their Foe 2/2");
        Say(game, "", "Ox");
        Play(game, "Psychic Pickpocket", "{4}{U}");
        Shows(game, "Foe field; Ox grave; Psychic Pickpocket 4/3");
    }

    [Theory]
    [InlineData("Rod of Ruin", "{3}{T}", "grave", 20)]
    [InlineData("Goblin Bombardment", "", "grave", 20)]
    [InlineData("Prodigal Sorcerer", "{T}", "field", 19)]
    public void Green_Slime_counters_the_abilities_of_artifacts_and_enchantments(string source, string cost, string where, int life)
    {
        var game = Start(second: new Do("P0"));
        Lay(game, $"their {source}, their Fodder 1/1");
        Pay(game, Id(game, source), cost, by: P1, settle: false);
        var it = As(game, "Green Slime", "{2}{G}");
        Shows(game, $"{source} {where}; life {life}");
        Assert.Equal("2/2 Flash,Foretell", Is(game, it));
    }

    [Fact]
    public void Green_Slime_destroys_the_enchantment_whose_trigger_it_counters_and_is_foretold()
    {
        var game = Start();
        var it = Held(game, "Green Slime");
        As(game, it, "{2}", "foretell");
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.False(For(game, it, "{G}", "foretold"));
        Turn(game, P1);
        Lay(game, "their Goblin Bomb");
        game.Emit(new StepBegan(Step.Upkeep, P1));
        game.CheckStateAndTriggers();
        As(game, it, "{G}", "foretold");
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, Id(game, "Goblin Bomb")));
        Assert.Equal(0, Times(game, "flip", P1));
    }

    [Theory]
    [InlineData("Prodigal Sorcerer", "{T}", true)]
    [InlineData("Rod of Ruin", "{3}{T}", true)]
    [InlineData("Goblin Bombardment", "", false)]
    public void Tishanas_Tidebinder_counters_an_ability_and_silences_its_source(string source, string cost, bool silenced)
    {
        var game = Start(second: new Do("P0"));
        Lay(game, $"their {source}, their Fodder 1/1, their Runt 1/1");
        var its = Id(game, source);
        Pay(game, its, cost, by: P1, settle: false);
        var it = As(game, "Tishana's Tidebinder", "{2}{U}");
        Assert.Equal(("3/2 Flash", 20), (Is(game, it), Life(game)));
        Turn(game, P1, Step.Untap, Step.Main1);
        Assert.Equal(!silenced, Offered(game, its, cost, by: P1));
        Dies(game, it);
        Assert.True(Offered(game, its, cost, by: P1));
    }

    [Fact]
    public void Tishanas_Tidebinder_counters_a_trigger_or_nothing()
    {
        var game = Start();
        Turn(game, P1);
        As(game, "Elvish Visionary", "{1}{G}", by: P1, settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        As(game, "Tishana's Tidebinder", "{2}{U}");
        Assert.Equal((0, 1), (Hand(game, P1), On(game, "Elvish Visionary", P1)));
        As(game, "Tishana's Tidebinder", "{2}{U}");
        Assert.Equal(2, On(game, "Tishana's Tidebinder"));
    }

    [Theory]
    [InlineData("Ox 2/3 {1}{G}", "{G}", "Ox d2; Marauding Raptor 2/3")]
    [InlineData("Rex 3/3 Dinosaur {2}{G}", "{1}{G}", "Rex d2; Marauding Raptor 4/3")]
    [InlineData("Hatchling 1/1 Dinosaur {G}", "{G}", "Hatchling grave; Marauding Raptor 4/3")]
    public void Marauding_Raptor_bites_what_it_helps_and_likes_Dinosaurs(string creature, string mana, string after)
    {
        var game = Start();
        Play(game, "Marauding Raptor", "{1}{R}");
        As(game, Card(creature), mana);
        Shows(game, after);
        Turn(game, P1);
        Lay(game, "their Foe 3/3 Dinosaur");
        Shows(game, "Foe d0; Marauding Raptor 2/3");
    }

    [Theory]
    [InlineData("Forest", 20, true)]
    [InlineData("Captivating Cave", 24, true)]
    [InlineData("no", 20, false)]
    public void Spelunking_puts_a_land_down_and_rewards_a_Cave(string land, int life, bool down)
    {
        var game = Start();
        Top(game, Body("Ox"));
        Lay(game, "hand Forest, hand Captivating Cave");
        Say(game, "", land);
        Play(game, "Spelunking", "{2}{G}");
        Assert.Equal((life, down ? 2 : 3, down ? 1 : 0), (Life(game), Hand(game), game.State.Battlefield.Count(x => x.Card.IsLand)));
        Hush(game);
        Assert.False(Tapped(game, PlayLand(game, "Fertile Thicket")));
    }

    [Theory]
    [InlineData("their top Last 1/1, their top Forest, their top D 1/1 red, their top C 1/1 gold, their top B 1/1 green, their top A 1/1 gold", 6)]
    [InlineData("their top C 1/1, their top B 1/1 colorless, their top A 1/1 colorless", 2)]
    [InlineData("their top C 1/1, their top Forest, their top A 1/1", 2)]
    [InlineData("their top C 1/1, their top B 1/1 red, their top A 1/1 green", 2)]
    public void Sphinxs_Tutelage_mills_on_while_two_cards_share_a_color(string library, int milled)
    {
        var game = Start();
        var it = Play(game, "Sphinx's Tutelage", "{2}{U}");
        Lay(game, library);
        Draws(game, 1);
        Assert.Equal(milled, Buried(game, P1));
        Draws(game, 1, P1);
        Assert.Equal(milled, Buried(game, P1));
        Lay(game, "hand Ox 2/2, 9 their top Plains");
        Pay(game, it, "{5}{U}");
        Assert.Equal((milled + 2, 1), (Buried(game, P1), Buried(game)));
    }

    [Theory]
    [InlineData("top Ox 2/2, Gimli 1/1 Dwarf", "yes", "Mine,Ox", "Trample", "Trample")]
    [InlineData("top Ox 2/2, Elrond 1/1 Elf", "yes", "Mine,Ox", "Hexproof", "Hexproof")]
    [InlineData("top Ox 2/2 Dwarf-Elf", "yes", "Mine,Ox", "Hexproof,Trample", "Hexproof,Trample")]
    [InlineData("top Ox 2/2, their Gimli 1/1 Dwarf", "yes", "Mine,Ox", "", "")]
    [InlineData("top Ox 2/2, Gimli 1/1 Dwarf", "no", "Mine", "", "")]
    [InlineData("top Ox is Artifact, Gimli 1/1 Dwarf", "yes", "Mine", "", "")]
    public void Doors_of_Durin_open_for_an_attacker_from_the_library(string board, string reveals, string attacking, string now, string theirTurn)
    {
        var game = Start();
        Play(game, "Doors of Durin", "{3}{R}{G}");
        Lay(game, "Mine 2/2, " + board);
        if (reveals == "no") Say(game, "reveal", "no");
        Declare(game, Id(game, "Mine"));
        Assert.Equal((attacking, "2"), (Attackers(game), Scried(game)));
        var ox = Id(game, "Ox");
        if (attacking == "Mine")
        {
            Assert.Equal(Zone.Library, In(game, ox));
            return;
        }
        Assert.Equal((true, now), (Tapped(game, ox), Kw(game, ox)));
        Turn(game, P1);
        Assert.Equal(theirTurn, Kw(game, ox));
        Turn(game, P0);
        Assert.Equal("", Kw(game, ox));
    }

    [Theory]
    [InlineData("Kraken 8/8 Kraken {6}{U}", "yes", "Krothuss, Lord of the Deep")]
    [InlineData("Kraken 8/8 Kraken {6}{U}", "no", "Runo Stromkirk")]
    [InlineData("Ox 5/5 {4}{G}", "yes", "Runo Stromkirk")]
    public void Runo_Stromkirk_turns_into_Krothuss_at_the_sight_of_a_giant(string creature, string reveals, string name)
    {
        var game = Start();
        Lay(game, "grave Rune is Instant, grave " + creature);
        var it = Play(game, "Runo Stromkirk // Krothuss, Lord of the Deep", "{1}{U}{B}");
        Assert.Equal(("1/4 Flying", creature.Split(' ')[0], creature.Split(' ')[0]), (Is(game, it), Offer(game), Tops(game, 1)));
        Say(game, "", reveals);
        Begin(game, Step.Upkeep);
        Assert.Equal((name, creature.Split(' ')[0]), (Called(game, it), Tops(game, 1)));
        if (name[0] == 'K') Assert.Equal("3/5 Flying", Is(game, it));
    }

    [Theory]
    [InlineData("Octopus", 2)]
    [InlineData("Bear", 1)]
    public void Krothuss_Lord_of_the_Deep_doubles_an_attacker(string type, int tokens)
    {
        var game = Start();
        Lay(game, "grave Kraken 8/8 Kraken {6}{U}");
        var it = Play(game, "Runo Stromkirk // Krothuss, Lord of the Deep", "{1}{U}{B}");
        Begin(game, Step.Upkeep);
        var ids = Lay(game, $"Mine 2/3 {type}, Idle 1/1");
        Declare(game, it, ids[0]);
        Assert.Equal((tokens, "Mine"), (Tokens(game).Count, Offer(game)));
        Assert.All(Tokens(game), x => Assert.Equal(("Mine", "2/3", true, true), (x.Card.Name, PT(game, x.Id), x.Tapped, x.Attacking)));
    }

    [Theory]
    [InlineData("Foe", "Foe exile", 1)]
    [InlineData("nothing", "Foe field", 0)]
    public void King_Solomons_Frogs_exile_a_dear_permanent_for_a_card(string pick, string after, int drawn)
    {
        var game = Start();
        Lay(game, "their Foe 3/3 {3}, their Runt 1/1 {2}, Mine 3/3 {3}, their Charm is Enchantment {4}");
        Say(game, "", pick);
        var it = Play(game, "King Solomon's Frogs", "{3}{W}");
        Shows(game, after + "; Runt field; Mine field; Charm field");
        Assert.Equal((drawn, 0, "Charm,Foe"), (Hand(game, P1), Hand(game), Offer(game)));
        Assert.True(Has(game, it, "Flash"));
        Pay(game, it, "{3}{T}");
        Assert.Equal((P0, Zone.Exile), (game.State.Monarch, In(game, it)));
    }

    [Fact]
    public void King_Solomons_Frogs_put_down_without_being_cast_do_nothing()
    {
        var game = Start();
        Lay(game, "their Foe 3/3 {3}");
        Come(game, Named("King Solomon's Frogs"));
        Shows(game, "Foe field");
    }

    [Theory]
    [InlineData("{3}{U}", 0, "no", 1, 1)]
    [InlineData("{5}{B}", 0, "yes", 2, 0)]
    [InlineData("{4}{U}", 1, "yes", 2, 0)]
    [InlineData("{3}{U}", 2, "yes", 2, 0)]
    public void Katara_Seeking_Revenge_keeps_what_she_draws_if_water_was_bent(string mana, int helpers, string bends, int hand, int buried)
    {
        var game = Start();
        Lay(game, $"hand Ox 2/2, {Math.Max(1, helpers)} Helper 1/1");
        Say(game, "", bends);
        var it = As(game, "Katara, Seeking Revenge", mana);
        Assert.Equal((hand, buried, helpers), (Hand(game), Buried(game), game.State.Battlefield.Count(x => x.Tapped)));
        Assert.Equal("3/3", PT(game, it));
        Grave(game, Of("Lore", "Sorcery", "Lesson"));
        Grave(game, Of("Creed", "Instant", "Lesson"));
        Grave(game, Of("Wisdom", "Instant", "Lesson"), P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData("{1}{R}", null, "Elk,Forest", "Ox")]
    [InlineData("{2}{B}{R}", "with spectacle", "Forest,Forest,Forest", "Elk,Ox")]
    public void Rix_Maadi_Reveler_rummages_or_refills(string mana, string way, string hand, string grave)
    {
        var game = Start(new Do("Ox"));
        var it = Held(game, "Rix Maadi Reveler");
        Lay(game, "hand Ox 2/2, hand Elk 1/1");
        Assert.False(For(game, it, "{2}{B}{R}", "with spectacle"));
        Gain(game, -1, P1);
        As(game, it, mana, way);
        Assert.Equal((hand, grave), (HandOf(game), GraveOf(game)));
    }

    [Fact]
    public void Bill_Potts_copies_the_first_spell_or_ability_a_turn_that_targets_Bill_alone()
    {
        var game = Start(new Do("Bill Potts|Mine"), new Do("Bill Potts"));
        var it = Play(game, "Bill Potts", "{3}{R}");
        Lay(game, "Mine 2/2, Unspeakable Symbol, their Foe 2/2");
        As(game, "Giant Growth", "{G}", by: P1);
        Assert.Equal("5/7", PT(game, it));
        As(game, "Tandem Tactics", "{1}{W}");
        Shows(game, "Bill Potts 6/9; Mine 3/4");
        Turn(game, P0);
        As(game, "Giant Growth", "{G}", settle: false);
        Settle(game, "Mine");
        Shows(game, "Bill Potts 5/7; Mine 5/5");
        As(game, "Giant Growth", "{G}");
        Shows(game, "Bill Potts 8/10; Mine 5/5");
        Turn(game, P0);
        Pay(game, Id(game, "Unspeakable Symbol"), settle: false);
        Settle(game, "Mine");
        Shows(game, "Bill Potts x1; Mine x1");
    }

    [Fact]
    public void Mirror_Shield_Hoplite_copies_a_backup_ability_once_a_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Mirror-Shield Hoplite", "{R}{W}");
        Assert.Equal("2/2 Vigilance", Is(game, it));
        Lay(game, "Mine 2/2, Other 2/2");
        As(game, "Golden-Scale Aeronaut", "{4}{W}", settle: false);
        ResolveTop(game);
        Settle(game, "Other");
        Shows(game, "Mine x1; Mine +Flying; Other x1; Other +Flying");
        As(game, "Golden-Scale Aeronaut", "{4}{W}");
        Shows(game, "Mine x2; Other x1");
        Turn(game, P1);
        Shows(game, "Mine -Flying; Other -Flying");
    }

    [Fact]
    public void Illusionists_Bracers_copy_what_their_bearer_does()
    {
        var game = Start(new Do("P1|Prodigal Sorcerer"));
        var it = Play(game, "Illusionist's Bracers", "{2}");
        Lay(game, "Prodigal Sorcerer, Rootwater Hunter, their Foe 1/9");
        Pay(game, it, "{3}", "equip");
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}", settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 19; Foe d1");
        Pay(game, Id(game, "Rootwater Hunter"), "{T}");
        Shows(game, "their life 18; Foe d1");
    }

    [Fact]
    public void The_Enigma_Jewel_makes_mana_for_abilities_and_becomes_the_Locus()
    {
        var game = Start(new Do("P1|Prodigal Sorcerer|Rod of Ruin|Rootwater Hunter|Mogg Fanatic"));
        var it = Play(game, "The Enigma Jewel // Locus of Enlightenment", "{U}");
        Assert.True(Tapped(game, it));
        Lay(game, "Prodigal Sorcerer, Rod of Ruin, grave Rootwater Hunter");
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{8}{U}", "craft"));
        var fanatic = Put(game, "Mogg Fanatic", zone: Zone.Graveyard);
        // Its own mana pays for an ability and for no spell.
        Pool(game, "");
        Assert.False(Playable(game, Held(game, Thing("Relic", "{2}", "Artifact"))));
        Assert.True(Offered(game, it, "{6}{U}", "craft"));
        game.Emit(new Tapped(it));
        Pay(game, it, "{8}{U}", "craft");
        Assert.Equal(("Locus of Enlightenment", "Exile,Exile"), (Called(game, it), Zones(game, fanatic, Id(game, "Rod of Ruin"))));
        Pay(game, it, "", "sacrifice");
        // (Not copied: the Locus is gone once its cost is paid.)
        Assert.Equal((19, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Locus_of_Enlightenment_uses_each_ability_once_a_turn_and_copies_it()
    {
        var game = Start(new Do("P1|Prodigal Sorcerer|Rootwater Hunter|Helix Pinnacle|Goblin Bombardment", number: 3));
        var it = Play(game, "The Enigma Jewel // Locus of Enlightenment", "{U}");
        Lay(game, "grave Prodigal Sorcerer, grave Rootwater Hunter, grave Helix Pinnacle, grave Goblin Bombardment, their Foe 1/9, Mogg Fanatic");
        Pay(game, it, "{8}{U}", "craft");
        for (var i = 0; i < 2; i++)
        {
            Use(game, it, "1 damage to any target");
            game.Emit(new Untapped(it));
        }
        Assert.Equal(16, Life(game, P1));
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("{t}", StringComparison.OrdinalIgnoreCase));
        Pool(game, "{3}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("{x}", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(6, Counters(game, it, "tower"));
        // Another permanent's ability too.
        Pay(game, Id(game, "Mogg Fanatic"), settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 15; Foe d1");
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Contains(Abilities(game, it), x => x.Text.Contains("{t}", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Rowans_Talent_teaches_a_planeswalker_and_copies_all_it_does()
    {
        var game = Start(new Do("Chandra, Novice Pyromancer|Mine|P1"));
        var walker = Put(game, "Chandra, Novice Pyromancer");
        var jace = Put(game, "Jace, the Mind Sculptor");
        Lay(game, "Mine 2/2, Other 2/2, their Foe 1/9");
        Play(game, "Rowan's Talent", "{2}{R}{R}");
        Assert.Equal("Chandra, Novice Pyromancer,Jace, the Mind Sculptor", Offer(game));
        Pool(game, "");
        game.Take(Abilities(game, walker).Single(x => x.Text.Contains("+2/+0 and gains first strike", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game, "Other");
        Shows(game, "Mine 4/2; Mine +FirstStrike; Mine +Trample; Other 4/2; Other +FirstStrike; Other +Trample");
        Assert.Equal(6, Loyalty(game, walker));
        Loyal(game, jace, "[0]");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Shows(game, "Mine 2/2; Mine -Trample");
        Turn(game, P0);
        Say(game, "", "P1");
        Loyal(game, walker, "[-2]", settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 18; Foe d2");
    }

    [Fact]
    public void Ertha_Jo_Frontier_Mentor_copies_abilities_aimed_at_creatures_and_players()
    {
        var game = Start(new Do("Mine|P1"));
        Play(game, "Ertha Jo, Frontier Mentor", "{2}{R}{W}");
        var token = Tokens(game).Single().Id;
        Assert.Equal("1/1 Red Creature Mercenary", Looks(game, token));
        Lay(game, "Mine 2/2, Other 2/2, their Foe 1/9, Prodigal Sorcerer, Relic Barrier, Stone is Artifact, Rock is Artifact");
        game.Emit(new SummoningSicknessCleared(P0));
        OnlyAsASorcery(game, token, "{T}");
        Pay(game, token, "{T}", settle: false);
        Settle(game, "Other");
        Shows(game, "Mine 3/2; Other 3/2");
        Say(game, "", "P1");
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}", settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 19; Foe d1");
        Say(game, "", "Stone");
        Pay(game, Id(game, "Relic Barrier"), "{T}", settle: false);
        Settle(game, "Rock");
        Shows(game, "Stone tapped; Rock untapped");
    }

    [Fact]
    public void Fire_Lord_Azula_doubles_what_is_cast_while_she_attacks()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Fire Lord Azula", "{1}{U}{B}{R}");
        Lay(game, "their Foe 1/9");
        As(game, "Shock", "{R}");
        Assert.Equal(18, Life(game, P1));
        Declare(game, it);
        Assert.Equal(2, game.P0().Pool.Of(Color.Red));
        var shock = Held(game, "Shock");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Assert.Equal(1, game.P0().Pool.Of(Color.Red));
        Settle(game, "Foe");
        Shows(game, "their life 16; Foe d2");
        As(game, Body("Imp", keywords: "Flash"), "{1}{G}");
        Assert.Equal(2, On(game, "Imp"));
        Strike(game);
        As(game, "Shock", "{R}");
        Shows(game, "their life 10; Foe d2");
    }

    [Fact]
    public void Sevinne_the_Chronoclasm_copies_the_first_spell_a_turn_from_the_graveyard()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Sevinne, the Chronoclasm", "{2}{U}{R}{W}");
        var ids = Lay(game, "grave Firebolt, grave Firebolt, grave Firebolt, their Foe 1/9");
        Hit(game, ids[3], it, 5);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
        As(game, "Shock", "{R}");
        Assert.Equal(18, Life(game, P1));
        As(game, ids[0], "{4}{R}", settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 16; Foe d2");
        As(game, ids[1], "{4}{R}", settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 14; Foe d2");
        Turn(game, P0);
        As(game, ids[2], "{4}{R}");
        Assert.Equal(10, Life(game, P1));
    }

    [Fact]
    public void Melek_Izzet_Paragon_copies_what_is_cast_from_the_library()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Melek, Izzet Paragon", "{4}{U}{R}");
        Assert.Equal("2/4", PT(game, it));
        var ids = Lay(game, "top Ox 2/2, top Shock, their Foe 1/9");
        As(game, "Shock", "{R}");
        Assert.Equal(18, Life(game, P1));
        As(game, ids[1], "{R}", settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 16; Foe d2");
        Assert.False(Playable(game, ids[0], "{1}{G}"));
        Assert.Contains(ids[0], game.Log.OfType<Revealed>().SelectMany(x => x.Objects));
    }

    [Fact]
    public void Unbound_Flourishing_doubles_X_or_copies()
    {
        var game = Start(new Do("P1", number: 2));
        Play(game, "Unbound Flourishing", "{2}{G}");
        Assert.Equal("5/4", PT(game, As(game, "Guiding Hydra", "{2}{W}")));
        Lay(game, "their Foe 1/9, Helix Pinnacle, Prodigal Sorcerer");
        As(game, "Blaze", "{2}{R}", settle: false);
        Settle(game, "Foe");
        Shows(game, "their life 18; Foe d2");
        As(game, "Shock", "{R}");
        Assert.Equal(16, Life(game, P1));
        Pool(game, "{2}");
        game.Take(Abilities(game, Id(game, "Helix Pinnacle")).Single(), P0);
        Settle(game);
        Assert.Equal(4, Counters(game, Id(game, "Helix Pinnacle"), "tower"));
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}");
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("Giant Growth", "{G}", "Mine", "Mine 5/5; Other 5/5")]
    [InlineData("Giant Growth", "{G}", "Foe", "Foe 4/12; Other 2/2")]
    [InlineData("Seeds of Strength", "{G}{W}", "Mine", "Mine 5/5; Other 5/5")]
    [InlineData("Tandem Tactics", "{1}{W}", "Mine|Third", "Mine 3/4; Third 3/4; Other 2/2")]
    public void Leyline_of_Resonance_copies_a_spell_for_one_creature_of_yours(string spell, string mana, string targets, string after)
    {
        var game = Start();
        Play(game, "Leyline of Resonance", "{2}{R}{R}");
        Lay(game, "Mine 2/2, Other 2/2, Third 2/2, their Foe 1/9");
        Say(game, "", targets);
        As(game, spell, mana, settle: false);
        Settle(game, "Other");
        Shows(game, after);
    }

    [Fact]
    public void Dovescape_makes_Birds_of_every_noncreature_spell()
    {
        var game = Start();
        As(game, "Dovescape", "{3}{W}{U}{W}");
        Spell(game, "{2}{R}", "Instant", P1);
        Assert.Equal(("Trick", "", 3), (GraveOf(game, P1), Made(game), Tokens(game, P1).Count));
        Assert.All(Tokens(game, P1), x => Assert.Equal(("1/1 White Blue Creature Bird", "1/1 Flying"), (Looks(game, x.Id), Is(game, x.Id))));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal(1, On(game, "Ox"));
        As(game, Thing("Stone", "{2}", "Artifact"), "{2}");
        Assert.Equal((2, 0), (Tokens(game).Count, On(game, "Stone")));
    }

    [Theory]
    [InlineData("sickness", "sickness", "Colorless Artifact Treasure", "")]
    [InlineData("sickness", "psychosis", "", "1")]
    public void Erestor_of_the_Council_profits_from_every_vote(string mine, string theirs, string made, string scried)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Assert.Equal("2/4", PT(game, Play(game, "Erestor of the Council", "{1}{G}{U}")));
        As(game, "Bite of the Black Rose", "{3}{B}");
        Assert.Equal((made, "", scried, 1), (Made(game, P1), Made(game), Scried(game), Hand(game)));
    }

    [Fact]
    public void Cityscape_Leveler_levels_as_it_is_cast_and_attacks()
    {
        var game = Start(new Do("Foe|Charm"));
        Lay(game, "their Foe 2/2, their Charm is Enchantment, their Plains, Mine 2/2");
        var it = Play(game, "Cityscape Leveler", "{8}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Shows(game, "Foe grave; Cityscape Leveler stack");
        Settle(game);
        var stone = Tokens(game, P1).Single();
        Assert.Equal(("Colorless Artifact Powerstone", true, "8/8 Trample,Unearth"), (Looks(game, stone.Id), stone.Tapped, Is(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Shows(game, "Charm grave; their tokens 2; tokens 0");
        Assert.DoesNotContain("Plains", Offer(game));
        Dies(game, it);
        Begin(game, Step.Main2);
        Say(game, "", "nothing");
        Pay(game, it, "{8}", "unearth");
        Assert.True(Has(game, it, "Haste"));
        Shows(game, "their tokens 2");
        Begin(game, Step.End);
        Shows(game, "Cityscape Leveler exile");
    }

    [Fact]
    public void Flamerush_Rider_copies_another_attacker_for_the_combat()
    {
        var game = Start();
        var it = Play(game, "Flamerush Rider", "{4}{R}");
        var ids = Lay(game, "Mine 2/2, Idle 2/2");
        Declare(game, it, ids[0]);
        var token = Tokens(game).Single();
        Assert.Equal(("Mine", true, true, "Mine"), (token.Card.Name, token.Tapped, token.Attacking, Offer(game)));
        Go(game, Step.CombatDamage);
        Shows(game, "their life 13; tokens 1");
        Go(game, Step.EndCombat);
        Shows(game, "tokens 0; Mine field");
    }

    [Fact]
    public void Flamerush_Rider_dashes_home()
    {
        var game = Start();
        var it = Way(game, "Flamerush Rider", "{2}{R}{R}", "with dash");
        Assert.True(Has(game, it, "Haste"));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Anikthea_Hand_of_Erebos_raises_enchantments_as_Zombies()
    {
        var game = Start(new Do("Goblin Bomb|Foster"));
        var ids = Lay(game, "grave Goblin Bomb, grave Foster, grave Marooned, grave Ox 2/2, Dryad 1/1, their Nymph is Enchantment-Creature");
        var it = Play(game, "Anikthea, Hand of Erebos", "{2}{W}{B}{G}");
        Assert.Equal("Foster,Goblin Bomb", Offer(game));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Goblin Bomb", "3/3 Black Creature Enchantment Zombie", "Menace", "Goblin Bomb"), (Called(game, token), Looks(game, token), Kw(game, token), ExileOf(game)));
        Assert.Equal(("4/4 Menace", "1/1", ""), (Is(game, it), Is(game, ids[4]), Kw(game, ids[5])));
        Toss(game, true);
        Begin(game, Step.Upkeep);
        Assert.Equal(1, Counters(game, token, "fuse"));
        Declare(game, it);
        Assert.Equal((2, 1), (Tokens(game).Count, On(game, "Foster")));
        Declare(game, it);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Helm_of_the_Host_copies_its_bearer_each_combat()
    {
        var game = Start(new Do("Ragavan, Nimble Pilferer"));
        var it = Play(game, "Helm of the Host", "{4}");
        Put(game, "Ragavan, Nimble Pilferer");
        Go(game, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Main1);
        Pay(game, it, "{5}", "equip");
        Go(game, Step.BeginCombat);
        var token = Tokens(game).Single().Id;
        Assert.Equal(("2/1 Red Creature Monkey Pirate", false, 2), (Looks(game, token), Now(game, token).Supertypes.Contains("Legendary"), On(game, "Ragavan, Nimble Pilferer")));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal((1, true), (Tokens(game).Count, Has(game, token, "Haste")));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(3, On(game, "Ragavan, Nimble Pilferer"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Ashling_the_Limitless_evokes_Elementals_and_copies_the_lost(bool pays, int kept)
    {
        var game = Start();
        Play(game, "Ashling, the Limitless", "{2}{R}");
        var ox = Held(game, Body("Ox", cost: "{5}{R}"));
        Assert.False(For(game, ox, "{4}"));
        var it = Held(game, Body("Spark", 3, 3, "Elemental", "{5}{R}"));
        Assert.False(For(game, it, "{3}", "with evoke"));
        As(game, it, "{4}", "with evoke");
        var token = Tokens(game).Single();
        Assert.Equal((Zone.Graveyard, "Spark", true), (In(game, it), token.Card.Name, Has(game, token.Id, "Haste")));
        Turn(game, P1, Step.End);
        Assert.Equal((1, false), (Tokens(game).Count, Has(game, token.Id, "Haste")));
        Turn(game, P0);
        if (pays) Lay(game, "Plains, Island, Swamp, Mountain, Forest");
        Begin(game, Step.End);
        Assert.Equal((kept, pays ? 5 : 0), (Tokens(game).Count, game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped)));
        // (Once paid for, it stays.)
        Turn(game, P0, Step.End);
        Assert.Equal(kept, Tokens(game).Count);
    }

    [Theory]
    [InlineData("grave Grifter's Blade", "2/2")]
    [InlineData("grave Stone is Artifact", "1/1")]
    public void Ratonhnhaketon_strikes_from_hiding_and_arms_an_Assassin(string board, string size)
    {
        var game = Start(new Do("Grifter's Blade"), new Do("Ratonhnhaké꞉ton"));
        var it = Play(game, "Ratonhnhaké꞉ton", "{W}{U}{B}");
        var foe = Lay(game, "their Foe 2/2, " + board)[0];
        Assert.True(Has(game, it, "Hexproof"));
        As(game, "Shock", "{R}", by: P1);
        Assert.DoesNotContain("Raton", Offer(game, who: P1));
        foe = Foe(game, name: "Guard");
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        var token = Tokens(game).Single().Id;
        Assert.Equal((17, $"{size} Black Creature Assassin", "Menace"), (Life(game, P1), Looks(game, token), Kw(game, token)));
        Assert.False(Has(game, it, "Hexproof"));
        Turn(game, P0, Step.Untap);
        Declare(game, it);
        Assert.Equal("Guard", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Jandor_Fortuned_Traveler_rides_animals_to_food_and_cards()
    {
        var game = Start(new Do("Helper"));
        Play(game, "Jandor, Fortuned Traveler", "{1}{R}{G}{W}");
        var ids = Lay(game, "Nag 2/2 Horse, Helper 2/2, Ox 3/3, their Camel 1/1 Camel, Weak 1/1");
        Assert.Equal((true, false, false), (Now(game, ids[0]).Subtypes.Contains("Mount"), Now(game, ids[2]).Subtypes.Contains("Mount"), Now(game, ids[3]).Subtypes.Contains("Mount")));
        Assert.False(Offered(game, ids[2], text: "saddle"));
        Pay(game, ids[0], "", "saddle");
        Shows(game, "Helper tapped; Nag untapped");
        Declare(game, ids[0], ids[2]);
        Assert.Equal(("4/4", "3/3", 1, "Colorless Artifact Food"), (PT(game, ids[0]), PT(game, ids[2]), Hand(game), Made(game)));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, ids[0]));
        Declare(game, ids[0]);
        Assert.Equal(("2/2", 1), (PT(game, ids[0]), Hand(game)));
    }

    [Theory]
    [InlineData("Shock", "{R}", true)]
    [InlineData("Plains", "", false)]
    public void Ragavan_Nimble_Pilferer_steals_a_card_for_the_turn(string card, string mana, bool playable)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Ragavan, Nimble Pilferer", "{R}");
        var top = Top(game, card, P1);
        Fight(game, [it]);
        Combat(game, Step.Main2, []);
        Assert.Equal(("2/1", 18, "Colorless Artifact Treasure", Zone.Exile), (PT(game, it), Life(game, P1), Made(game), In(game, top)));
        Assert.Equal(playable, Playable(game, top, mana));
        var later = Top(game, card, P1);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        if (playable) As(game, top, mana);
        Assert.Equal(playable ? 14 : 16, Life(game, P1));
        Turn(game, P0);
        Assert.False(Playable(game, later, mana));
    }

    [Fact]
    public void Ragavan_Nimble_Pilferer_dashes_home()
    {
        var game = Start();
        var it = Way(game, "Ragavan, Nimble Pilferer", "{1}{R}", "with dash");
        Assert.True(Has(game, it, "Haste"));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void The_Belligerent_attacks_and_opens_the_library_for_the_turn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "The Belligerent", "{2}{U}{R}");
        Lay(game, "Helper 3/3");
        var ids = Deck(game, "Forest Ox:3 Rune:1:Instant Elk:2");
        Assert.False(Playable(game, ids[0]));
        Pay(game, it, "", "crew");
        Assert.Equal(("5/5", true), (PT(game, it), Tapped(game, Id(game, "Helper"))));
        Declare(game, it);
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Strike(game);
        Combat(game, Step.Main2, []);
        Assert.False(Playable(game, ids[1], "{3}"));
        Land(game, ids[0]);
        As(game, ids[1], "{3}");
        As(game, ids[2], "{1}");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, ids[0], ids[1], ids[2]));
        Turn(game, P0);
        Assert.False(Playable(game, ids[3], "{2}"));
    }

    [Theory]
    [InlineData(2, "4/4", false)]
    [InlineData(3, "5/5", true)]
    [InlineData(0, "2/2", false)]
    public void Obsessive_Pursuit_costs_life_for_Clues_and_rewards_sacrifice(int sacrificed, string size, bool lifelink)
    {
        var game = Start(new Do("P1|Mine"));
        Play(game, "Obsessive Pursuit", "{1}{B}");
        Assert.Equal((19, "Colorless Artifact Clue"), (Life(game), Made(game)));
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((18, 2), (Life(game), On(game, "Clue")));
        var mine = Lay(game, "Mine 2/2, Goblin Bombardment, 3 Fodder 1/1")[0];
        Say(game, "", "Fodder|P1");
        for (var i = 0; i < sacrificed; i++) Pay(game, Id(game, "Goblin Bombardment"));
        Hush(game);
        Declare(game, mine);
        Assert.Equal((size, lifelink), (PT(game, mine), Has(game, mine, "Lifelink")));
        Turn(game, P1);
        Assert.Equal((size, false), (PT(game, mine), Has(game, mine, "Lifelink")));
    }

    [Fact]
    public void Azula_On_the_Hunt_pays_a_life_for_a_Clue_and_two_red_mana()
    {
        var game = Start();
        var it = Play(game, "Azula, On the Hunt", "{3}{B}");
        Declare(game, it);
        Assert.Equal((19, "Colorless Artifact Clue", 2, "4/3"), (Life(game), Made(game), game.P0().Pool.Of(Color.Red), PT(game, it)));
        Pool(game, "");
        Pay(game, Tokens(game).Single().Id, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(13)]
    public void Ancient_Copper_Dragon_rolls_for_Treasure(int roll)
    {
        var game = Start();
        var it = Play(game, "Ancient Copper Dragon", "{4}{R}{R}");
        Load(game, roll);
        Fight(game, [it]);
        Assert.Equal(("6/5 Flying", 14, roll, roll), (Is(game, it), Life(game, P1), game.LastDice.Single(), On(game, "Treasure")));
    }

    [Fact]
    public void Fires_of_Mount_Doom_melt_what_their_target_bears()
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 2/5, their worn Grifter's Blade, their worn Marooned, their Other 2/5, their worn Bonesplitter, Mine 2/5, worn Darksteel Axe, their Silver-Inlaid Dagger");
        Play(game, "Fires of Mount Doom", "{2}{R}");
        Assert.Equal("Foe,Other", Offer(game));
        Shows(game, "Foe d2; Grifter's Blade grave; Marooned field; Bonesplitter field; Silver-Inlaid Dagger field; Other d0");
    }

    [Theory]
    [InlineData("Rune:0:Instant")]
    [InlineData("Forest")]
    public void Fires_of_Mount_Doom_burn_everybody_for_the_card_they_lend(string card)
    {
        var game = Start();
        var it = Play(game, "Fires of Mount Doom", "{2}{R}");
        var ids = Deck(game, card + " Ox:1");
        Pay(game, it, "{2}{R}");
        Assert.Equal("Exile,Library", Zones(game, ids));
        As(game, Body("Held", cost: "{1}"), "{1}");
        Assert.Equal("20:20", Lives(game));
        if (card == "Forest") Land(game, ids[0]); else As(game, ids[0], "");
        game.Emit(new Tapped(ids[0]));
        Assert.Equal("18:18", Lives(game));
        Pay(game, it, "{2}{R}");
        Turn(game, P0);
        Assert.False(Playable(game, ids[1], "{1}"));
        Assert.Equal("18:18", Lives(game));
    }

    [Theory]
    [InlineData("their Foe 2/2", "Foe grave; life 24")]
    [InlineData("their Foe 2/6", "Foe grave; life 20")]
    [InlineData("their Foe 2/9", "Foe d6; life 20")]
    public void Cramped_Vents_crush_a_creature_and_gain_the_excess(string board, string after)
    {
        var game = Start(new Do("Foe"));
        Lay(game, board);
        As(game, "Cramped Vents // Access Maze", "{3}{B}");
        Shows(game, after);
    }

    [Fact]
    public void Access_Maze_lets_life_pay_for_one_spell_in_each_of_your_turns()
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 2/2");
        var it = As(game, "Cramped Vents // Access Maze", "{3}{B}");
        var (ox, elk, rune) = (Held(game, Body("Ox", cost: "{3}{G}")), Held(game, Body("Elk", cost: "{2}{G}")), Held(game, Trick("{1}{R}", "Instant")));
        Assert.False(Playable(game, ox));
        Pool(game, "{5}{B}{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == it), P0);
        Settle(game);
        Assert.Equal((0, 24), (game.P0().Pool.Total, Life(game)));
        As(game, ox, "");
        Assert.Equal((20, 1), (Life(game), On(game, "Ox")));
        Assert.False(Playable(game, elk));
        Assert.True(Playable(game, elk, "{2}{G}"));
        Turn(game, P1);
        Assert.False(Playable(game, rune));
        Turn(game, P0);
        As(game, elk, "");
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("P1", 17, 0)]
    [InlineData("Foe", 20, 3)]
    [InlineData("Kaito, Dancing Shadow", 20, 0)]
    public void Oath_of_Kaya_hits_any_target_and_gains_three(string target, int life, int damage)
    {
        var game = Start(new Do(target));
        var kaito = Put(game, "Kaito, Dancing Shadow", P1);
        Lay(game, "their Foe 1/9");
        Play(game, "Oath of Kaya", "{1}{W}{B}");
        Assert.Equal((life, damage, 23), (Life(game, P1), Damage(game, Id(game, "Foe")), Life(game)));
        Assert.Equal(target[0] == 'K' ? Zone.Graveyard : Zone.Battlefield, In(game, kaito));
    }

    [Theory]
    [InlineData(true, "25:15")]
    [InlineData(false, "23:17")]
    public void Oath_of_Kaya_punishes_attacks_on_your_planeswalkers(bool walker, string lives)
    {
        var game = Start(new Do("P1"));
        Play(game, "Oath of Kaya", "{1}{W}{B}");
        var kaito = Put(game, "Kaito, Dancing Shadow");
        var ids = Lay(game, "their Foe 1/1, their Other 1/1");
        Turn(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [.. ids], ids.ToImmutableDictionary(x => x, _ => walker ? TargetRef.Of(kaito) : TargetRef.Of(P0))));
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Orcish_Bowmasters_shoot_for_each_extra_card_an_opponent_draws()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Orcish Bowmasters", "{1}{B}");
        Assert.Equal(("1/1 Flash", 19, "1/1 Black Creature Army Orc"), (Is(game, it), Life(game, P1), Made(game)));
        Draws(game, 1);
        Assert.Equal(19, Life(game, P1));
        Draws(game, 1, P1);
        Assert.Equal((18, "2/2 Black Creature Army Orc"), (Life(game, P1), Made(game)));
        Turn(game, P1, Step.Draw);
        Assert.Equal((18, 2), (Life(game, P1), Hand(game, P1)));
        Draws(game, 2, P1);
        Assert.Equal((16, "4/4 Black Creature Army Orc"), (Life(game, P1), Made(game)));
    }

    [Fact]
    public void Whispering_Snitch_bites_at_the_first_surveil_of_each_turn()
    {
        var game = Start();
        Assert.Equal("1/3", PT(game, Play(game, "Whispering Snitch", "{1}{B}")));
        Lay(game, "Rummaging Wizard, their Rummaging Wizard");
        var wizards = game.State.Battlefield.Where(x => x.Card.Name == "Rummaging Wizard").Select(x => x.Id).ToList();
        Pay(game, wizards[1], "{2}{U}", by: P1);
        Assert.Equal("20:20", Lives(game));
        Pay(game, wizards[0], "{2}{U}");
        Assert.Equal("21:19", Lives(game));
        Pay(game, wizards[0], "{2}{U}");
        Assert.Equal("21:19", Lives(game));
        Turn(game, P1);
        Pay(game, wizards[0], "{2}{U}");
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData("Mine", "Mine exile", 1)]
    [InlineData("nothing", "Mine field", 0)]
    public void Ennis_Debate_Moderator_sends_a_creature_away_for_a_moment(string pick, string after, int counters)
    {
        var game = Start();
        Lay(game, "grown Mine 2/2, their Foe 2/2");
        Say(game, "", pick);
        var it = Play(game, "Ennis, Debate Moderator", "{1}{W}");
        Shows(game, after + "; Foe field");
        Assert.Equal("Mine", Offer(game));
        Turn(game, P1, Step.End);
        Shows(game, $"Mine field; Mine x{1 - counters}");
        Assert.Equal(0, Counters(game, it));
        Turn(game, P0, Step.End);
        Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Ennis_Debate_Moderator_grows_at_the_end_of_a_turn_with_a_card_exiled()
    {
        var game = Start(new Do("Mine"));
        Lay(game, "Mine 2/2");
        var it = Play(game, "Ennis, Debate Moderator", "{1}{W}");
        Begin(game, Step.End);
        Shows(game, "Mine field; Ennis, Debate Moderator 2/2");
    }

    [Fact]
    public void Oath_of_Teferi_blinks_a_permanent_and_doubles_planeswalkers()
    {
        var game = Start(new Do("Mine"));
        Lay(game, "grown Mine 2/2, their Foe 2/2, tapped Forest");
        Play(game, "Oath of Teferi", "{3}{W}{U}");
        Assert.Equal("Forest,Mine", Offer(game));
        Shows(game, "Mine exile");
        Begin(game, Step.End);
        Shows(game, "Mine field; Mine x0");
        Turn(game, P0);
        var kaito = Put(game, "Kaito, Dancing Shadow");
        Loyal(game, kaito, "[0]");
        Loyal(game, kaito, "[+1]");
        Assert.Empty(Abilities(game, kaito));
        Assert.Equal((4, 1), (Loyalty(game, kaito), Hand(game)));
    }

    [Theory]
    [InlineData("my spell")]
    [InlineData("their spell")]
    [InlineData("their attack")]
    [InlineData("his attack")]
    public void Norin_the_Wary_flees_from_everything(string what)
    {
        var game = Start();
        var it = Play(game, "Norin the Wary", "{R}");
        var foe = Lay(game, "their Foe 2/2")[0];
        Assert.Equal(Zone.Battlefield, In(game, it));
        if (what == "their attack") Turn(game, P1);
        if (what == "my spell") As(game, Body("Ox"), "{1}{G}", settle: false);
        else if (what == "their spell") Spell(game, "{1}", by: P1, settle: false);
        else Declare(game, what == "his attack" ? it : foe);
        game.CheckStateAndTriggers();
        if (what.EndsWith("spell")) ResolveTop(game);
        Assert.Equal((Zone.Exile, what.EndsWith("spell") ? 1 : 0), (In(game, it), game.State.Stack.Count));
        Settle(game);
        Begin(game, Step.End, game.State.ActivePlayer);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Elkin_Lair_forces_a_card_to_be_played_or_lost(bool play)
    {
        var game = Start();
        Play(game, "Elkin Lair", "{3}{R}");
        var mine = Lay(game, "hand Ox 2/2, their hand Elk 1/1")[0];
        var elk = Id(game, "Elk");
        Turn(game, P1, Step.Upkeep, Step.Main1);
        Assert.Equal("Exile,Hand", Zones(game, elk, mine));
        Assert.False(Playable(game, elk, "{1}{G}"));
        Assert.True(Playable(game, elk, "{1}{G}", P1));
        if (play) As(game, elk, "{1}{G}", by: P1);
        Go(game, Step.End);
        Assert.Equal(play ? Zone.Battlefield : Zone.Graveyard, In(game, elk));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((Zone.Exile, true), (In(game, mine), Playable(game, mine, "{1}{G}")));
        // Nothing in hand, nothing exiled.
        Turn(game, P1, Step.Upkeep, Step.End);
        Assert.Equal("", ExileOf(game, P1));
    }

    [Theory]
    [InlineData("their tapped Foe 4/4", "d3")]
    [InlineData("their tapped Foe 4/3", "grave")]
    public void Swooping_Pteranodon_carries_a_creature_off_and_drops_it_on_a_land(string board, string after)
    {
        var game = Start();
        var it = As(game, "Swooping Pteranodon", "{3}{R}{W}");
        Assert.Equal("3/3 Flying,Haste", Is(game, it));
        Lay(game, board + ", their Plains, Forest");
        var foe = Id(game, "Foe");
        Lay(game, "Rex 3/3 Dinosaur");
        Assert.Equal(P1, game.State.Object(foe).Controller);
        Come(game, Body("Wing", 1, 1, "Dinosaur", keywords: "Flying"));
        Assert.Equal((P0, false, "Flying,Haste"), (game.State.Object(foe).Controller, Tapped(game, foe), Kw(game, foe)));
        Say(game, "", "Forest");
        Begin(game, Step.End);
        Shows(game, "Foe " + after);
        Assert.Equal(("Forest,Plains", Id(game, "Forest")), (Offer(game), game.Log.OfType<DamageDealt>().Single().Source.Value));
        if (after == "grave") return;
        Turn(game, P1);
        Assert.Equal((P1, ""), (game.State.Object(foe).Controller, Kw(game, foe)));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 16)]
    public void Dragonhawk_Fates_Tempest_deals_damage_for_each_card_left_in_exile(bool play, int life)
    {
        var game = Start();
        Lay(game, "Big 4/4, Small 3/3, their Foe 9/9");
        var ids = Deck(game, "Rune:1:Instant Forest Ox:3");
        var it = Play(game, "Dragonhawk, Fate's Tempest", "{3}{R}{R}");
        Assert.Equal(("5/5 Flying", "Exile,Exile,Library"), (Is(game, it), Zones(game, ids)));
        if (play) As(game, ids[0], "{1}");
        Begin(game, Step.End);
        Assert.Equal(life, Life(game, P1));
        Turn(game, P0);
        Assert.False(Playable(game, ids[1]));
        Dies(game, Id(game, "Big"));
        Declare(game, it);
        Assert.Equal(Zone.Exile, In(game, ids[2]));
        Begin(game, Step.End);
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void Rionya_Fire_Dancer_dances_with_one_more_for_each_spell()
    {
        var game = Start(new Do("Mine"));
        Assert.Equal("3/4", PT(game, Play(game, "Rionya, Fire Dancer", "{3}{R}{R}")));
        Lay(game, "Mine 2/2, their Foe 2/2");
        Spell(game, "{1}", "Instant");
        Spell(game, "{1}", "Sorcery");
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", "Instant", P1);
        Go(game, Step.BeginCombat);
        Assert.Equal((3, "Mine"), (Tokens(game).Count, Offer(game)));
        Assert.All(Tokens(game), x => Assert.Equal(("Mine", "2/2 Haste"), (x.Card.Name, Is(game, x.Id))));
        Begin(game, Step.End);
        Shows(game, "tokens 0; Mine field");
        Turn(game, P0, Step.BeginCombat);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Grimgrin_Corpse_Born_rises_on_sacrifice_and_destroys_as_he_attacks()
    {
        var game = Start(new Do("Foe|Fodder"));
        var it = Play(game, "Grimgrin, Corpse-Born", "{3}{U}{B}");
        Assert.True(Tapped(game, it));
        Assert.False(Offered(game, it));
        Lay(game, "Fodder 1/1, their Foe 2/2, their Other 2/2, their Charm is Enchantment");
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        Pay(game, it);
        Assert.Equal((false, "6/6"), (Tapped(game, it), PT(game, it)));
        Shows(game, "Fodder grave");
        Declare(game, it);
        Assert.Equal(("7/7", "Foe,Other"), (PT(game, it), Offer(game)));
        Shows(game, "Foe grave; Other field");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [it], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        game.MoveToZone(Id(game, "Other"), Zone.Hand);
        Settle(game);
        Assert.Equal("7/7", PT(game, it));
    }

    [Theory]
    [InlineData("Stone", "Stone grave")]
    [InlineData("nothing", "Stone field")]
    public void Wakka_Devoted_Guardian_breaks_an_artifact_and_inspires_the_team(string pick, string after)
    {
        var game = Start();
        var it = Play(game, "Wakka, Devoted Guardian", "{2}{G}{W}");
        Lay(game, "their Stone is Artifact, Rock is Artifact, Mine 2/2, their Foe 2/2");
        Assert.Equal("4/4 Reach,Trample", Is(game, it));
        Begin(game, Step.End);
        Shows(game, "Mine x0");
        Say(game, "", pick);
        Fight(game, [it]);
        Assert.Equal("Stone", Offer(game));
        Begin(game, Step.End);
        Shows(game, after + "; Rock field; Wakka, Devoted Guardian x1; Mine x1; Foe x0");
    }

    [Theory]
    [InlineData("Mine|Other", "Mine +Trample; Other +Trample; Foe -Trample", 2)]
    [InlineData("Mine|Other|Foe", "Mine x1; Other x1; Foe x1; Foe +Trample", 3)]
    [InlineData("Mine", "Mine x3; Mine +Trample; Other -Trample", 1)]
    [InlineData("nothing", "Mine x0; Mine -Trample", 0)]
    public void Rhino_Terrible_Trampler_wrecks_and_rallies(string picks, string after, int helped)
    {
        var game = Start();
        Lay(game, "their Stone is Artifact, Mine 2/2, Other 2/2, their Foe 2/2, their Charm is Enchantment");
        Say(game, "", "Stone|" + picks);
        var it = Play(game, "Rhino, Terrible Trampler", "{4}{G}{G}");
        Assert.Equal("7/6 Trample", Is(game, it));
        Shows(game, "Stone grave; " + after);
        Assert.Equal((helped == 0 ? 0 : 3, "Foe,Mine,Other"), (new[] { "Mine", "Other", "Foe" }.Sum(x => Counters(game, Id(game, x))), Offer(game)));
        Turn(game, P1);
        Shows(game, "Mine -Trample");
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(0, 24)]
    public void Cruel_Grimnarch_takes_a_card_or_gains_four(int held, int life)
    {
        var game = Start();
        Lay(game, $"{held} their hand Plains, hand Ox 2/2");
        var it = Play(game, "Cruel Grimnarch", "{5}{B}");
        Assert.Equal(("5/5 Deathtouch", life, 0, held, 1), (Is(game, it), Life(game), Hand(game, P1), Buried(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("their hand Ox 2/2", 20)]
    [InlineData("their hand Plains", 17)]
    [InlineData("their Ox 2/2", 17)]
    public void Kroxa_Titan_of_Deaths_Hunger_takes_a_card_or_three_life(string board, int life)
    {
        var game = Start();
        Lay(game, board);
        var it = Play(game, "Kroxa, Titan of Death's Hunger", "{B}{R}");
        Assert.Equal((Zone.Graveyard, life, 0, 20), (In(game, it), Life(game, P1), Hand(game, P1), Life(game)));
    }

    [Fact]
    public void Kroxa_Titan_of_Deaths_Hunger_escapes_and_stays()
    {
        var game = Start();
        var it = Grave(game, "Kroxa, Titan of Death's Hunger");
        Lay(game, "4 grave Rune is Instant");
        Assert.False(For(game, it, "{B}{B}{R}{R}", "with escape"));
        Lay(game, "grave Rune is Instant");
        Assert.False(For(game, it, "{1}{B}{R}{R}", "with escape"));
        As(game, it, "{B}{B}{R}{R}", "with escape");
        Assert.Equal((Zone.Battlefield, "6/6", 5, 17), (In(game, it), PT(game, it), game.P0().Exile.Count, Life(game, P1)));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("sacrifice", "Mine grave; Held hand; life 20")]
    [InlineData("discard", "Mine field; Held grave; life 20")]
    [InlineData("life", "Mine field; Held hand; life 16")]
    public void Dusk_Mangler_costs_one_of_three_and_takes_all_three(string pays, string after)
    {
        var game = Start(new Do(says: pays));
        Lay(game, "Mine 2/2, hand Held 1/1, their Foe 2/2, their Charm is Enchantment, their hand Ox 2/2");
        var it = As(game, "Dusk Mangler", "{5}{B}{B}");
        Shows(game, after + "; their life 16; Foe grave; Charm field; Ox grave");
        Assert.Equal("5/4", PT(game, it));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Hopeless_Nightmare_haunts_as_it_comes_and_scries_as_it_goes(int held)
    {
        var game = Start();
        Lay(game, $"{held} their hand Ox 2/2");
        var it = Play(game, "Hopeless Nightmare", "{B}");
        Assert.Equal((0, 18, ""), (Hand(game, P1), Life(game, P1), Scried(game)));
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Graveyard, "2"), (In(game, it), Scried(game)));
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 2)]
    [InlineData(2, 0, 0)]
    public void Jiang_Yanggu_Alone_strengthens_a_lone_attacker(int attackers, int before, int counters)
    {
        var game = Start();
        var it = Play(game, "Jiang Yanggu, Alone", "{4}{R}");
        Assert.Equal("4/4 Menace", Is(game, it));
        var ids = Lay(game, "Mine 2/2, Other 2/2, hand Ox 1/1, hand Ox 1/1, their hand Elk 1/1");
        if (before == 1) { game.Discard(P0, ids[2]); Settle(game); }
        Declare(game, [.. ids.Take(attackers)]);
        Assert.Equal((counters, attackers == 1 ? before + 1 : 0, 2 - before), (Counters(game, ids[0]), Buried(game), Hand(game)));
    }

    [Fact]
    public void Paleontologists_Pick_Axe_digs_and_becomes_a_Dinosaur_Headdress()
    {
        var game = Start(new Do("Mine|Ox"));
        var it = Play(game, "Paleontologist's Pick-Axe // Dinosaur Headdress", "{2}");
        var mine = Lay(game, "Mine 2/2, grave Ox 5/4 Ox red, grave Elk 3/3 Elk, hand Held is Instant")[0];
        Pay(game, it, "{1}", "equip");
        Say(game, "", "Held");
        Declare(game, mine);
        Shows(game, "Held grave; hand 1");
        Say(game, "", "Ox|Elk");
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Pay(game, it, "{5}", "craft", settle: false);
        Say(game, "", "Mine|Elk");
        Settle(game);
        Assert.Equal(("Dinosaur Headdress", mine, "3/3 Green Creature Elk"), (Called(game, it), On(game, it), Looks(game, mine)));
        var other = Mine(game, 1, 1, "Other");
        Say(game, "", "Other|Ox");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("2/2 Green Creature Bear", "5/4 Red Creature Ox"), (Looks(game, mine), Looks(game, other)));
    }

    [Fact]
    public void Adventurers_Airship_loots_as_it_attacks()
    {
        var game = Start(new Do("Helper"));
        var it = Play(game, "Adventurer's Airship", "{3}");
        Lay(game, "Helper 2/2, Weak 1/1, hand Ox 2/2");
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        Pay(game, it, "", "crew");
        Assert.Equal("3/2 Crew,Flying", Is(game, it));
        Shows(game, "Helper tapped; Weak untapped");
        Say(game, "", "Ox");
        Declare(game, it);
        Shows(game, "Ox grave; hand 1");
    }

    [Theory]
    [InlineData(1, 19, 0)]
    [InlineData(0, 20, 0)]
    public void Gibbering_Descent_wears_everyone_down_but_the_hellbent(int held, int life, int left)
    {
        var game = Start();
        Play(game, "Gibbering Descent", "{4}{B}{B}");
        Lay(game, $"{held} hand Ox 2/2, their hand Elk 1/1, their hand Elk 1/1");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((19, 1, 20), (Life(game, P1), Hand(game, P1), Life(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, left, 1), (Life(game), Hand(game), Hand(game, P1)));
        // Their upkeep isn't skipped though their hand is empty.
        Turn(game, P1, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("{2}{B}{B}", Zone.Battlefield)]
    [InlineData("{3}{B}", Zone.Graveyard)]
    public void Gibbering_Descent_is_cast_for_its_madness(string mana, Zone zone)
    {
        var game = Start();
        var it = Held(game, "Gibbering Descent");
        game.Discard(P0, it);
        Pool(game, mana);
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(3, "{3}{R}{R}")]
    [InlineData(8, "{R}{R}")]
    public void Bedlam_Reveler_is_cheaper_for_each_spell_in_the_graveyard(int spells, string mana)
    {
        var game = Start();
        Lay(game, $"{spells - 1} grave Rune is Instant, grave Rite is Sorcery, grave Stone is Artifact, 2 hand Ox 2/2, their grave Rune is Instant");
        var it = Play(game, "Bedlam Reveler", mana);
        Assert.Equal(("3/4 Prowess", 3, spells + 3, "Forest,Forest,Forest"), (Is(game, it), Hand(game), Buried(game), HandOf(game)));
        Spell(game, "{1}");
        Assert.Equal("4/5", PT(game, it));
    }

    [Theory]
    [InlineData(0, "{5}{R}")]
    [InlineData(2, "{3}{R}")]
    public void Fugitive_Codebreaker_is_unmasked_for_a_new_hand(int spells, string mana)
    {
        var game = Start();
        var it = As(game, "Fugitive Codebreaker", "{3}", "face down");
        Assert.Equal("2/2", PT(game, it));
        Lay(game, $"{spells} grave Rune is Instant, 2 hand Ox 2/2");
        Assert.Equal(2, Hand(game));
        Unmask(game, it, mana);
        Assert.Equal(("2/1 Haste,Prowess", "Forest,Forest,Forest", spells + 2), (Is(game, it), HandOf(game), Buried(game)));
    }

    [Fact]
    public void Fugitive_Codebreaker_cast_face_up_keeps_the_hand()
    {
        var game = Start();
        Lay(game, "2 hand Ox 2/2");
        var it = Play(game, "Fugitive Codebreaker", "{1}{R}");
        Assert.Equal(("2/1", "Ox,Ox"), (PT(game, it), HandOf(game)));
    }

    [Fact]
    public void Hellcarver_Demon_gives_up_everything_for_six_cards()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Hellcarver Demon", "{3}{B}{B}{B}");
        Lay(game, "Mine 2/2, 2 Swamp, Charm is Enchantment, 2 hand Runt 1/1, their Foe 2/2");
        var ids = Lay(game, "top Seventh 1/1, top Forest, top Stone is Artifact, top Ox 2/2, top Shock, top Rune is Instant, top Elk 1/1").Reverse().ToArray();
        Assert.Equal("6/6 Flying", Is(game, it));
        Say(game, "Elk", "no");
        Fight(game, [it]);
        Shows(game, "Hellcarver Demon field; Mine grave; Swamp grave; Charm grave; hand 0; Foe field; their life 12");
        Assert.Equal("Exile,Graveyard,Graveyard,Battlefield,Battlefield,Exile,Library", Zones(game, ids));
    }

    [Theory]
    [InlineData(0, "5/5 Menace")]
    [InlineData(1, "5/5 Menace")]
    [InlineData(2, "3/3")]
    public void Carnage_Interpreter_trades_a_hand_for_Clues(int then, string size)
    {
        var game = Start();
        Lay(game, "3 hand Ox 2/2");
        var it = As(game, "Carnage Interpreter", "{1}{B}{R}");
        Assert.Equal((0, 3, 4, 4), (Hand(game), Buried(game), On(game, "Clue"), Tokens(game).Count));
        Draws(game, then);
        Assert.Equal(size, Is(game, it));
    }

    [Fact]
    public void Psychic_Vortex_costs_ever_more_cards_and_a_land_and_hand_each_turn()
    {
        var game = Start();
        var it = Play(game, "Psychic Vortex", "{2}{U}{U}");
        Lay(game, "2 Island, Mine 2/2, their Forest");
        Begin(game, Step.Upkeep);
        Assert.Equal((1, 1), (Counters(game, it, "age"), Hand(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 3), (Counters(game, it, "age"), Hand(game)));
        Begin(game, Step.End, P1);
        Assert.Equal((2, 3), (On(game, "Island"), Hand(game)));
        Begin(game, Step.End);
        Assert.Equal((1, 0, 4, 1), (On(game, "Island"), Hand(game), Buried(game), On(game, "Mine")));
        Say(game, "", "no");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Barbed_Shocker_trades_a_whole_hand()
    {
        var game = Start();
        var it = Play(game, "Barbed Shocker", "{3}{R}");
        Assert.Equal("2/2 Haste,Trample", Is(game, it));
        Lay(game, "3 their hand Ox 2/2, hand Elk 1/1");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(("Plains,Plains,Plains", "Ox,Ox,Ox", "Elk"), (HandOf(game, P1), GraveOf(game, P1), HandOf(game)));
        Fight(game, [it]);
        Assert.Equal((3, 6), (Hand(game, P1), Buried(game, P1)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Varina_Lich_Queen_profits_from_each_attacking_Zombie(int zombies, int each)
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Varina, Lich Queen", "{1}{W}{U}{B}");
        var ids = Lay(game, "Ghoul 1/1 Zombie, Mine 1/1, 3 hand Ox 2/2");
        Declare(game, [.. new[] { it, ids[0] }.Take(zombies), ids[1]]);
        Assert.Equal((3, each, 20 + each), (Hand(game), Buried(game), Life(game)));
        Lay(game, $"{2 - each} grave Rune is Instant");
        Pay(game, it, "{2}");
        Assert.Equal(("2/2 Black Creature Zombie", true, 0, 2), (Made(game), Tokens(game).Single().Tapped, Buried(game), game.P0().Exile.Count));
        Assert.False(Offered(game, it, "{2}"));
    }

    [Theory]
    [InlineData("Dungeon Geists", "{2}{U}{U}", "3/3 Flying", "stays", true)]
    [InlineData("Dungeon Geists", "{2}{U}{U}", "3/3 Flying", "dies", false)]
    [InlineData("Dungeon Geists", "{2}{U}{U}", "3/3 Flying", "changes sides", false)]
    [InlineData("Ty Lee, Chi Blocker", "{2}{U}", "2/1 Flash,Prowess", "stays", true)]
    [InlineData("Ty Lee, Chi Blocker", "{2}{U}", "2/1 Flash,Prowess", "dies", false)]
    [InlineData("Ty Lee, Chi Blocker", "{2}{U}", "2/1 Flash,Prowess", "changes sides", false)]
    public void Dungeon_Geists_and_Ty_Lee_hold_a_creature_down_while_you_control_them(string name, string mana, string looks, string then, bool held)
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 2/2, their tapped Other 2/2, Mine 2/2");
        var it = Play(game, name, mana);
        Assert.Equal((looks, name[0] == 'D' ? "Foe,Other" : "Foe,Mine,Other,Ty Lee, Chi Blocker"), (Is(game, it), Offer(game)));
        Shows(game, "Foe tapped; Mine untapped");
        Turn(game, P1, Step.Untap);
        Shows(game, "Foe tapped; Other untapped");
        if (then == "dies") Dies(game, it);
        if (then == "changes sides")
        {
            Give(game, it, P1);
            Settle(game);
            Give(game, it, P0);
        }
        Turn(game, P1, Step.Untap);
        Assert.Equal(held, Tapped(game, Id(game, "Foe")));
    }

    [Fact]
    public void Dread_Wight_paralyzes_what_it_fights_until_four_mana_is_paid()
    {
        var game = Start();
        var it = Play(game, "Dread Wight", "{3}{B}{B}");
        var ids = Lay(game, "their Foe 0/9, their Other 0/9, their Third 0/9");
        Fight(game, [it], (ids[0], it), (ids[1], it));
        Assert.Equal(("1,1,0", "TTU"), (Counted(game, "paralyzation", ids), Turned(game, ids)));
        Turn(game, P1, Step.Untap, Step.Main1);
        Assert.Equal("TTU", Turned(game, ids));
        Pay(game, ids[0], "{4}", by: P1);
        Assert.Equal("0,1,0", Counted(game, "paralyzation", ids));
        Turn(game, P1, Step.Untap, Step.Main1);
        Assert.Equal("UTU", Turned(game, ids));
        // As it blocks, too.
        game.Emit(new Untapped(it));
        Fight(game, [ids[2]], (it, ids[2]));
        Assert.Equal("0,1,1", Counted(game, "paralyzation", ids));
    }

    [Theory]
    [InlineData("", 6, "grave")]
    [InlineData("{2}", 6, "grave")]
    public void Frost_Titan_counters_what_isnt_paid_for(string mana, int toughness, string shock)
    {
        var game = Start(new Do("Foe"), new Do("Frost Titan"));
        Lay(game, "their Foe 2/2, their Prodigal Sorcerer");
        var it = Play(game, "Frost Titan", "{4}{U}{U}");
        As(game, "Shock", "{R}", by: P1, settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((mana == "" ? 0 : 2, $"6/{toughness}"), (Damage(game, it), PT(game, it)));
        Shows(game, "Shock " + shock);
        Pay(game, Id(game, "Prodigal Sorcerer"), "{T}", by: P1, settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal(mana == "" ? 0 : 3, Damage(game, it));
        Say(game, "", "Frost Titan");
        As(game, "Giant Growth", "{G}");
        Assert.Equal("9/9", PT(game, it));
    }

    [Fact]
    public void Frost_Titan_freezes_a_permanent_for_one_untap_step()
    {
        var game = Start(new Do("Foe"));
        Lay(game, "their Foe 2/2, their tapped Plains, Mine 1/1");
        var it = Play(game, "Frost Titan", "{4}{U}{U}");
        Assert.Equal("Foe,Frost Titan,Mine,Plains", Offer(game));
        Turn(game, P1, Step.Untap);
        Shows(game, "Foe tapped; Plains untapped");
        Turn(game, P1, Step.Untap);
        Shows(game, "Foe untapped");
        Turn(game, P0);
        Say(game, "", "Plains");
        Declare(game, it);
        Shows(game, "Plains tapped");
        Turn(game, P1, Step.Untap);
        Shows(game, "Plains tapped");
    }

    [Theory]
    [InlineData("their Foe 2/2", "Foe", 2)]
    [InlineData("their grown Foe 2/2", "Foe", 4)]
    [InlineData("their Foe 2/2", "Sazh Katzroy", 2)]
    public void Sazh_Katzroy_adds_a_counter_and_doubles_them(string board, string target, int counters)
    {
        var game = Start();
        foreach (var card in new[] { Body("Hen", type: "Bird"), Body("Ox"), Named("Stomping Ground") }) Put(game, card, P0, Zone.Library);
        Say(game, "", "Hen");
        var it = Play(game, "Sazh Katzroy", "{3}{G}");
        Assert.Equal(("Hen", "3/3"), (HandOf(game), PT(game, it)));
        Assert.Equal("Forest,Hen", string.Join(",", Offer(game).Split(',').Distinct()));
        Lay(game, board);
        Say(game, "", target);
        Declare(game, it);
        Assert.Equal(counters, Counters(game, Id(game, target)));
    }

    [Fact]
    public void Midnight_Oil_burns_down_with_cards_and_life()
    {
        var game = Start();
        var it = Play(game, "Midnight Oil", "{2}{B}{B}");
        Assert.Equal(7, Counters(game, it, "hour"));
        Turn(game, P0, Step.Draw);
        Assert.Equal((2, 5), (Hand(game), Counters(game, it, "hour")));
        Turn(game, P1, Step.Draw);
        Assert.Equal((2, 5, 20), (Hand(game), Counters(game, it, "hour"), Life(game)));
        Turn(game, P0);
        Draws(game, 5);
        Turn(game, P1);
        Settle(game);
        // Seven in hand, five may stay.
        Assert.Equal((5, 2, 18), (Hand(game), Buried(game), Life(game)));
        Count(game, it, "hour", -4);
        Turn(game, P0, Step.Draw);
        Assert.Equal((7, 0), (Hand(game), Counters(game, it, "hour")));
    }

    [Theory]
    [InlineData("yes", 4, 2)]
    [InlineData("no", 2, 0)]
    public void Clive_Ifrits_Dominant_may_trade_a_hand_for_his_devotion(string wants, int hand, int buried)
    {
        var game = Start();
        Lay(game, "Imp 1/1 red {R}, Cub 1/1 gold {R}{G}, their Foe 1/1 red, Ox 2/2, 2 hand Elk 1/1");
        Say(game, "", wants);
        var it = Play(game, "Clive, Ifrit's Dominant // Ifrit, Warden of Inferno", "{4}{R}{R}");
        Assert.Equal((hand, buried, "5/5"), (Hand(game), Buried(game), PT(game, it)));
    }

    [Fact]
    public void Ifrit_Warden_of_Inferno_fights_burns_and_turns_back()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Clive, Ifrit's Dominant // Ifrit, Warden of Inferno", "{4}{R}{R}");
        Lay(game, "their Foe 2/2");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{4}{R}{R}{T}"));
        Begin(game, Step.Main1);
        Pay(game, it, "{4}{R}{R}{T}");
        Assert.Equal(("Ifrit, Warden of Inferno", "9/9", 1, 2), (Called(game, it), PT(game, it), Counters(game, it, "lore"), Damage(game, it)));
        Shows(game, "Foe grave");
        foreach (var name in new[] { "Ifrit, Warden of Inferno", "Clive, Ifrit's Dominant" })
        {
            var made = game.Log.Count;
            Turn(game, P0, Step.Main1);
            Assert.Equal((name, 4), (Called(game, it), game.Log.Skip(made).OfType<ManaAdded>().Where(x => x.Color == Color.Red).Sum(x => x.Amount)));
        }
    }

    [Fact]
    public void Market_Gnome_pays_out_as_it_dies_or_is_crafted_with()
    {
        var game = Start(new Do("Market Gnome"));
        var it = Play(game, "Market Gnome", "{W}");
        Assert.Equal("0/3", PT(game, it));
        Dies(game, it);
        Assert.Equal((21, 1), (Life(game), Hand(game)));
        var other = Put(game, "Market Gnome");
        game.MoveToZone(other, Zone.Exile);
        Settle(game);
        Assert.Equal((21, 1), (Life(game), Hand(game)));
        var axe = Put(game, "Paleontologist's Pick-Axe // Dinosaur Headdress");
        var third = Put(game, "Market Gnome");
        Say(game, "", "no");
        Say(game, "xile", "Market Gnome");
        Pay(game, axe, "{5}", "craft", settle: false);
        Assert.Equal(Zone.Exile, In(game, third));
        Top1(game);
        Assert.Equal((22, 2, Zone.Exile), (Life(game), Hand(game), In(game, axe)));
    }

    [Fact]
    public void Vaultborn_Tyrant_feeds_on_the_strong_and_returns_as_an_artifact()
    {
        var game = Start();
        var it = Play(game, "Vaultborn Tyrant", "{5}{G}{G}");
        Assert.Equal(("6/6 Trample", 23, 1), (Is(game, it), Life(game), Hand(game)));
        Lay(game, "Big 4/4, Small 3/3, their Foe 5/5");
        Assert.Equal((26, 2), (Life(game), Hand(game)));
        Dies(game, it);
        var token = Tokens(game).Single().Id;
        Assert.Equal(("6/6 Green Artifact Creature Dinosaur", 29, 3), (Looks(game, token), Life(game), Hand(game)));
        Dies(game, token);
        Assert.Equal((0, 29), (Tokens(game).Count, Life(game)));
    }

    [Fact]
    public void Pact_Weapon_defers_death_and_feeds_on_its_bearer()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Pact Weapon", "{3}{B}");
        var mine = Lay(game, "Mine 2/2, top Forest, top Ox 1/1 {4}, hand Held 1/1")[0];
        Pay(game, it, "", "equip");
        Shows(game, "Held grave");
        Assert.Equal(mine, On(game, it));
        Declare(game, mine);
        Assert.Equal(("6/6", 16, "Ox"), (PT(game, mine), Life(game), HandOf(game)));
        Assert.Contains(Id(game, "Ox"), game.Log.OfType<Revealed>().SelectMany(x => x.Objects));
        Gain(game, -30);
        Assert.False(game.State.Over);
        Dies(game, mine);
        Assert.True(game.State.Over);
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("no")]
    public void Vislor_Turlough_may_join_an_opponent_who_pays_for_his_cards(string wants)
    {
        var game = Start();
        Lay(game, "2 hand Ox 2/2, 4 their hand Elk 1/1");
        Say(game, "", wants);
        var it = Play(game, "Vislor Turlough", "{3}{B}");
        var (owner, other) = wants == "yes" ? (P1, P0) : (P0, P1);
        Assert.Equal((owner, "2/5"), (game.State.Object(it).Controller, PT(game, it)));
        var held = Hand(game, owner);
        Begin(game, Step.End, other);
        Assert.Equal("20:20", Lives(game));
        Begin(game, Step.End, owner);
        Assert.Equal((held + 1, 20 - held - 1, 20), (Hand(game, owner), Life(game, owner), Life(game, other)));
        // Goaded in their hands: it attacks though they name nobody.
        Turn(game, owner);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(wants == "yes" ? "Vislor Turlough" : "", Attackers(game));
    }

    [Fact]
    public void Slitherwisp_drains_for_each_other_spell_with_flash()
    {
        var game = Start();
        var it = Play(game, "Slitherwisp", "{U}{B}{B}");
        Assert.Equal(("3/2 Flash", "20:20"), (Is(game, it), Lives(game)));
        As(game, Body("Imp", keywords: "Flash"), "{1}{G}");
        Assert.Equal(("20:19", 1), (Lives(game), Hand(game)));
        As(game, Body("Ox"), "{1}{G}");
        Spell(game, "{1}");
        Assert.Equal("20:19", Lives(game));
        As(game, "Slitherwisp", "{U}{B}{B}");
        Assert.Equal(("20:18", 2), (Lives(game), Hand(game)));
        As(game, Body("Imp", keywords: "Flash"), "{1}{G}", by: P1);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Conciliators_Duelist_draws_and_blinks_a_creature_for_a_spell_at_one()
    {
        var game = Start();
        var it = Play(game, "Conciliator's Duelist", "{W}{W}{B}{B}");
        Assert.Equal(("4/3", 1, "19:19"), (PT(game, it), Hand(game), Lives(game)));
        Lay(game, "Mine 2/2, their grown Foe 2/2");
        Say(game, "", "P1");
        As(game, "Shock", "{R}");
        Shows(game, "Foe field; Mine field");
        Say(game, "", "Mine");
        As(game, "Giant Growth", "{G}", settle: false);
        Say(game, "", "Foe");
        game.CheckStateAndTriggers();
        Settle(game);
        Shows(game, "Foe exile; Mine 5/5");
        Begin(game, Step.End);
        Shows(game, "Foe field; Foe theirs; Foe x0");
    }

    // What was mended for a card of the parcel, with a card beside it that says the same.

    [Theory]
    [InlineData("Shock", "yes", "Insectile Aberration")]
    [InlineData("Shock", "no", "Delver of Secrets")]
    [InlineData("Forest", "yes", "Delver of Secrets")]
    public void Delver_of_Secrets_turns_for_a_spell_that_was_revealed(string top, string reveals, string name)
    {
        var game = Start();
        var it = Play(game, "Delver of Secrets // Insectile Aberration", "{U}");
        Deck(game, top);
        Say(game, "", reveals);
        Begin(game, Step.Upkeep);
        Assert.Equal((name, top), (Called(game, it), Tops(game, 1)));
    }

    [Theory]
    [InlineData("Ox 2/2", "4/4")]
    [InlineData("Shock", "3/3")]
    public void Agathas_Soul_Cauldron_aims_its_counter_once_a_creature_is_exiled(string card, string size)
    {
        var game = Start();
        var it = Play(game, "Agatha's Soul Cauldron", "{2}");
        Lay(game, "grave " + card);
        Pay(game, it, "{T}", settle: false);
        var mine = Mine(game, 3, 3);
        Settle(game);
        Assert.Equal((size, 1), (PT(game, mine), game.P0().Exile.Count));
    }

    [Fact]
    public void Obscura_Interceptor_connives_and_returns_a_spell()
    {
        var game = Start(new Do("Ox|Trick"));
        Lay(game, "hand Ox 2/2");
        var theirs = Spell(game, "{1}", by: P1, settle: false);
        var it = As(game, "Obscura Interceptor", "{1}{W}{U}{B}");
        Assert.Equal(("4/2", "Ox", Zone.Hand, "Trick"), (PT(game, it), GraveOf(game), In(game, theirs), Offer(game)));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Drop_of_Honey_asks_once_which_of_the_weakest_goes(string pick)
    {
        var game = Start(new Do(pick));
        Lay(game, "their Foe 2/5, Mine 2/3, Big 4/4");
        Play(game, "Drop of Honey", "{G}");
        Begin(game, Step.Upkeep);
        Shows(game, $"{pick} grave; Big field");
        Assert.Equal((1, "Foe,Mine", 2), (Of(game).Offers.Count, Offer(game), game.State.Battlefield.Count(x => x.Card.IsCreature)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Leyline_of_Resonance_may_begin_the_game_on_the_battlefield(bool wants, int there)
    {
        var game = Game.Start([Cards.DeckOf("A", (Named("Leyline of Resonance"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 41))],
            [new Do(no: wants ? null : "begin", yes: wants), new Do()], seed: 1, handSize: 1, shuffle: false);
        Assert.Equal(there, On(game, "Leyline of Resonance"));
    }
}
