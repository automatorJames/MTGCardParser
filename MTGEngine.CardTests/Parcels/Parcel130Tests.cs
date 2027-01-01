using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 130: a hundred and one cards with an ability that no other card has, from the longest texts on.</summary>
public sealed class Parcel130Tests : CardPlay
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && !(x is "Haunt" or "Crew" or "Ward" or "Craft" or "Devour" or "Convoke" or "Evoke" or "LivingMetal" or "Delve" or "Myriad" or "Training" or "Toxic" or "Modular" or "Mutate" or "Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Devoid" or "Protection" || x.StartsWith("ProtectionFrom"))).Order());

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

    static bool Goaded(Game game, ObjectId id) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(game.State));

    static string Phased(Game game) => string.Join(",", game.State.All.Where(x => x.PhasedOut).Select(x => x.Card.Name).Order());

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string Attackers(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", int power = 1, int toughness = 1, string cost = "") => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>The library is these cards alone.</summary>
    static ObjectId[] Only(Game game, string cards, PlayerId? of = null)
    {
        game.Emit(new LibraryShuffled(of ?? P0, []));
        return Deck(game, cards, of);
    }

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static List<ObjectId> Copies(Game game, string name) => [.. game.State.Battlefield.Where(x => x.Card.Name == name).Select(x => x.Id)];

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

    [Theory]
    [InlineData("odd", "Late,Nil,Two")]
    [InlineData("even", "Three")]
    public void Twins_of_Discord_keeps_creatures_of_an_odd_or_even_mana_value_from_blocking_when_you_attack(string quality, string blocking)
    {
        var game = Start(new Do(says: quality));
        Play(game, "Twins of Discord", "{7}");
        var mine = Mine(game);
        List<ObjectId> foes = [Foe(game, name: "Nil", cost: ""), Foe(game, name: "Two"), Foe(game, name: "Three", cost: "{2}{G}")];
        Assert.Equal("Mine", Declare(game, mine));
        foes.Add(Foe(game, name: "Late", cost: "{3}{G}"));
        Assert.Equal(blocking, string.Join(",", Blocks(game, [.. foes.Select(x => (x, mine))]).Split(',').Order()));
        Strike(game);
        All(game);
        Turn(game, P1);
        Turn(game, P0);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(2, Of(game).Asked.Count(x => x is ChooseOne) + 1);
    }

    [Fact]
    public void Twins_of_Discord_gives_your_other_colorless_creatures_bloodthirst_2_each()
    {
        var game = Start();
        var it = Play(game, "Twins of Discord", "{7}");
        var early = As(game, Golem("Early"), "{2}");
        Assert.Equal("8/6 2/2", PTs(game, it, early));
        Hit(game, it, P1, 1, false);
        var (golem, green, theirs) = (As(game, Golem(), "{2}"), As(game, Body("Ox"), "{1}{G}"), Put(game, Golem("Theirs"), P1));
        Assert.Equal("4/4 2/2 2/2 2/2", PTs(game, golem, green, theirs, early));
        Assert.Equal("10/8", PT(game, As(game, "Twins of Discord", "{7}")));
        Assert.Equal("6/6", PT(game, As(game, Golem(), "{2}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, As(game, Golem(), "{2}")));
    }

    [Theory]
    [InlineData("{2}{G}", "{R}{W}{B}", 17)]
    [InlineData("{U}", "{R}", 19)]
    public void The_Ruinous_Powers_lets_you_cast_their_top_card_for_any_color_this_turn_and_its_owner_loses_its_mana_value(string cost, string mana, int life)
    {
        var game = Start();
        Play(game, "The Ruinous Powers", "{2}{B}{R}");
        var ox = Top(game, Body("Ox", cost: cost), P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Ox", false), (ExileOf(game, P1), For(game, ox, mana)));
        Go(game, Step.Main1);
        Spell(game, "{1}");
        Assert.Equal("20:20", Lives(game));
        foreach (var less in TooLittle(mana).Where(x => Symbols(x).Count < Symbols(mana).Count)) Assert.False(For(game, ox, less));
        As(game, ox, mana);
        Assert.Equal(($"20:{life}", P0), (Lives(game), game.State.Object(ox).Controller));
    }

    [Fact]
    public void The_Ruinous_Powers_takes_lands_too_and_ends_with_the_turn_and_waits_for_your_upkeep()
    {
        var game = Start();
        Put(game, "The Ruinous Powers");
        Deck(game, "Island Ox:1", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", ExileOf(game, P1));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        var island = Id(game, "Island");
        Assert.Equal(("Island", Zone.Exile), (ExileOf(game, P1), In(game, island)));
        Land(game, island);
        Assert.Equal((Zone.Battlefield, P0, "20:20"), (In(game, island), game.State.Object(island).Controller, Lives(game)));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        var ox = Id(game, "Ox");
        Assert.True(Playable(game, ox, "{1}"));
        Assert.False(Playable(game, ox, "{1}", P1));
        Turn(game, P1);
        Assert.False(Playable(game, ox, "{1}"));
        Turn(game, P0);
        Assert.False(Playable(game, ox, "{1}"));
    }

    [Theory]
    [InlineData("artifact", "Golem,Stone,Theirs")]
    [InlineData("creature", "Foe,Golem,Mine")]
    [InlineData("land", "Forest,Plains")]
    [InlineData("enchantment", "Charm,Teferi's Realm")]
    public void Teferis_Realm_phases_out_all_nontoken_permanents_of_the_type_the_player_chooses(string type, string gone)
    {
        var game = Start(new Do(says: type), new Do(says: "land"));
        var it = Play(game, "Teferi's Realm", "{1}{U}{U}");
        Mine(game); Foe(game); Stone(game); Stone(game, P1, "Theirs"); Put(game, Golem(), P0); Put(game, "Forest"); Put(game, "Plains", P1); Charm(game, P1);
        var token = Token(game);
        var aura = Wear(game, "Pacifism", token, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((gone, Zone.Battlefield, Zone.Battlefield), (Phased(game), In(game, token), In(game, aura)));
        Turn(game, P1, Step.Untap);
        Assert.Equal(string.Join(",", gone.Split(',').Where(x => x is not ("Foe" or "Theirs" or "Plains" or "Charm"))), Phased(game));
        Turn(game, P0, Step.Untap);
        Assert.Equal(("", Zone.Battlefield), (Phased(game), In(game, it)));
    }

    [Fact]
    public void Teferis_Realm_asks_each_player_in_their_own_upkeep_and_leaves_when_another_world_comes()
    {
        var game = Start(new Do(says: "land"), new Do(says: "creature"));
        var it = Put(game, "Teferi's Realm");
        Mine(game); Foe(game); Put(game, "Forest");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Foe,Mine", Phased(game));
        Turn(game, P0, Step.Untap, Step.Upkeep, Step.Main1);
        Assert.Equal("Foe,Forest", Phased(game));
        var next = As(game, "Teferi's Realm", "{1}{U}{U}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, next));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zurgo_Stormrender_draws_for_a_creature_token_that_was_attacking_and_drains_for_another(bool dies)
    {
        var game = Start();
        var it = Play(game, "Zurgo Stormrender", "{R}{W}{B}");
        Declare(game, it);
        var token = Tokens(game).Single();
        Assert.Equal(("1/1 Red Creature Warrior", true, true), (Looks(game, token.Id), token.Attacking, token.Tapped));
        if (dies) Dies(game, token.Id);
        Assert.Equal((dies ? 1 : 0, "20:20"), (Hand(game), Lives(game)));
        Blocks(game);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal((0, dies ? 1 : 0, dies ? "20:17" : "20:15"), (Tokens(game).Count, Hand(game), Lives(game)));
    }

    [Fact]
    public void Zurgo_Stormrender_counts_every_creature_token_of_yours_that_leaves_with_him_and_nothing_else()
    {
        var game = Start();
        var it = Put(game, "Zurgo Stormrender");
        Dies(game, Mine(game));
        Dies(game, Token(game, P1));
        Dies(game, Put(game, Thing("Clue", "", "Artifact") with { IsToken = true }, P0));
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
        game.MoveToZone(Token(game), Zone.Hand);
        Settle(game);
        Assert.Equal((0, "20:19"), (Hand(game), Lives(game)));
        game.DestroyTogether([it, Token(game), Token(game)]);
        Settle(game);
        Assert.Equal((0, "20:17"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("Ox", 3, 17, 3)]
    [InlineData("Ox", 4, 16, 4)]
    public void Hans_Eriksson_brings_a_creature_along_attacking_and_fights_it(string card, int power, int life, int hurt)
    {
        var game = Start();
        var it = Play(game, "Hans Eriksson", "{2}{R}{G}");
        var ox = Top(game, Body(card, power, 5));
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, true, true, 1, 0), (In(game, ox), Tapped(game, ox), game.State.Object(ox).Attacking, Damage(game, ox), Hand(game)));
        if (power == 3) Assert.Equal(hurt, Damage(game, it));
        else Assert.Equal(Zone.Graveyard, In(game, it));
        Blocks(game);
        Strike(game);
        Assert.Equal($"20:{(power == 3 ? life - 1 : life)}", Lives(game));
    }

    [Fact]
    public void Hans_Eriksson_takes_another_card_to_hand_and_may_send_the_creature_at_a_planeswalker()
    {
        var game = Start(new Do("Jace Beleren"));
        var it = Put(game, "Hans Eriksson");
        var rune = Deck(game, "Rune:2:Artifact")[0];
        Declare(game, it);
        Assert.Equal((Zone.Hand, 0), (In(game, rune), Damage(game, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        var jace = Put(game, "Jace Beleren", P1);
        Top(game, Body("Ox", 1, 5));
        Settle(game);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Blocks(game);
        Strike(game);
        Assert.Equal((19, 2), (Life(game, P1), Loyalty(game, jace)));
    }

    [Theory]
    [InlineData(true, 0, 1)]
    [InlineData(false, 3, 0)]
    public void Kitnap_takes_a_creature_tapped_and_stuns_it_unless_a_card_was_given(bool promised, int stun, int cards)
    {
        var game = Start(new Do("Foe", yes: promised));
        var foe = Foe(game);
        var it = Play(game, "Kitnap", "{2}{U}{U}");
        Assert.Equal((P0, true, stun, cards, 0), (game.State.Object(foe).Controller, Tapped(game, foe), Counters(game, foe, "stun"), Hand(game, P1), Hand(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((!promised, Math.Max(0, stun - 1)), (Tapped(game, foe), Counters(game, foe, "stun")));
        Dies(game, it);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Fact]
    public void Magnanimous_Magistrate_reprieves_your_dead_for_counters_as_many_as_their_mana_value()
    {
        var game = Start();
        var it = Play(game, "Magnanimous Magistrate", "{5}{W}");
        Assert.Equal(("3/4", 5), (PT(game, it), Counters(game, it, "reprieve")));
        foreach (var other in new[] { Foe(game), Token(game, cost: "{1}"), Mine(game, name: "Free", cost: "") })
        {
            Dies(game, other);
            Assert.Equal((5, true), (Counters(game, it, "reprieve"), game.State.Object(other)?.Zone != Zone.Battlefield));
        }
        var two = Mine(game);
        Dies(game, two);
        Assert.Equal((3, Zone.Battlefield), (Counters(game, it, "reprieve"), In(game, two)));
        var four = Mine(game, cost: "{3}{G}");
        Dies(game, four);
        Assert.Equal((3, Zone.Graveyard), (Counters(game, it, "reprieve"), In(game, four)));
        var stolen = Foe(game, cost: "{2}{G}");
        Give(game, stolen, P0);
        Dies(game, stolen);
        Assert.Equal((0, Zone.Battlefield, P1), (Counters(game, it, "reprieve"), In(game, stolen), game.State.Object(stolen).Controller));
    }

    [Fact]
    public void Magnanimous_Magistrate_may_leave_them_dead()
    {
        var game = Start(new Do(yes: false));
        var (it, two) = (Enter(game, "Magnanimous Magistrate"), Mine(game));
        Dies(game, two);
        Assert.Equal((5, Zone.Graveyard), (Counters(game, it, "reprieve"), In(game, two)));
    }

    [Theory]
    [InlineData("Beast", 3, "Bear", 1, 1, 1)]
    [InlineData("Beast", 2, "Bear", 5, 1, 0)]
    [InlineData("Beast", 3, "Human", 1, 0, 0)]
    public void Henry_Wu_rewards_exploiting_a_creature_that_is_no_Human(string victim, int power, string type, int exploiter, int cards, int treasures)
    {
        var game = Start(new Do(victim));
        Say(game, "sacrifice a creature?", "no");
        Put(game, "Henry Wu, InGen Geneticist");
        var beast = Mine(game, power, 3, victim, type);
        Settle(game);
        Say(game, "sacrifice a creature?", "yes");
        var before = (Hand(game), Tokens(game).Count);
        As(game, Body("Lab Tech", exploiter, 1, "Human"), "{1}{G}");
        Assert.Equal((Zone.Graveyard, cards, treasures), (In(game, beast), Hand(game) - before.Item1, Tokens(game).Count - before.Item2));
    }

    [Fact]
    public void Henry_Wu_has_exploit_himself_and_gives_it_to_no_other_kind_of_creature()
    {
        var game = Start(new Do("Beast|Ox"));
        var beast = Mine(game, 3, 3, "Beast");
        var wu = Play(game, "Henry Wu, InGen Geneticist", "{B}{G}{U}");
        Assert.Equal((Zone.Graveyard, 1, 1, "1/4"), (In(game, beast), Hand(game), On(game, "Treasure"), PT(game, wu)));
        var ox = As(game, Body("Ox"), "{1}{G}");
        Put(game, Body("Theirs", type: "Human"), P1);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 1), (In(game, ox), Hand(game)));
    }

    [Theory]
    [InlineData("Shock", "Shock", true, 18, "Shock", "Shock")]
    [InlineData("Shock", "Shock", false, 20, "Shock", "Shock")]
    [InlineData("Shock", "Forest", true, 20, "Shock", "")]
    [InlineData("Forest", "Shock", true, 20, "", "Shock")]
    public void Mysterious_Stranger_casts_a_copy_of_one_of_the_spells_from_both_graveyards(string mine, string theirs, bool cast, int life, string exiled, string theirExiled)
    {
        var game = Start(new Do("Shock|P1", yes: cast));
        Grave(game, mine);
        Grave(game, theirs, P1);
        Turn(game, P1);
        var it = As(game, "Mysterious Stranger", "{2}{R}{R}");
        Assert.Equal(("3/2", exiled, theirExiled, $"20:{life}"), (PT(game, it), ExileOf(game), ExileOf(game, P1), Lives(game)));
        Assert.Equal((mine == "Forest" ? "Forest" : "", theirs == "Forest" ? "Forest" : ""), (GraveOf(game), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData(2, false, 0, 1, 3)]
    [InlineData(3, true, 0, 1, 3)]
    [InlineData(5, true, 1, 1, 3)]
    [InlineData(9, true, 1, 1, 3)]
    [InlineData(10, true, 1, 2, 6)]
    public void Kinetic_Ooze_does_more_the_greater_x_was(int x, bool destroyed, int cards, int small, int big)
    {
        var game = Start(new Do("Rock|Small|Big|Kinetic Ooze"));
        var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P1);
        var (one, two, bare) = (Mine(game, name: "Small"), Foe(game, name: "Big"), Mine(game, name: "Small"));
        Count(game, one, "+1/+1", 1);
        Count(game, two, "+1/+1", 3);
        var it = As(game, "Kinetic Ooze", $"{{{x}}}{{G}}");
        Assert.Equal((x, destroyed ? Zone.Graveyard : Zone.Battlefield, cards), (Counters(game, it), In(game, rock), Hand(game)));
        Assert.Equal($"{small},{big},0", Counted(game, "+1/+1", one, two, bare));
    }

    [Theory]
    [InlineData("Ox:8", true, true)]
    [InlineData("Ox:8", false, false)]
    [InlineData("Ox:9", true, false)]
    public void Breaching_Dragonstorm_casts_the_next_nonland_card_if_it_costs_no_more_than_8(string card, bool yes, bool cast)
    {
        var game = Start(new Do(yes: yes));
        Deck(game, $"Island Plains {card} Cow:2");
        Play(game, "Breaching Dragonstorm", "{4}{R}");
        Assert.Equal((cast ? Zone.Battlefield : Zone.Hand, "Island,Plains", "Cow"), (In(game, Id(game, "Ox")), ExileOf(game), Tops(game, 1)));
    }

    [Fact]
    public void Breaching_Dragonstorm_goes_back_to_its_owners_hand_when_a_Dragon_of_yours_enters()
    {
        var game = Start();
        var it = Put(game, "Breaching Dragonstorm");
        Come(game, Body("Theirs", type: "Dragon"), P1);
        Come(game, Body("Ox"));
        Assert.Equal(Zone.Battlefield, In(game, it));
        Come(game, Body("Wyrm", type: "Dragon"));
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Stone", 2)]
    [InlineData("Charm", 2)]
    [InlineData("Stone Charm", 3)]
    public void Banish_into_Fable_is_copied_for_an_artifact_and_for_an_enchantment(string have, int times)
    {
        var game = Start(new Do("Foe"));
        Of(game).Fresh = true;
        if (have.Contains("Stone")) Stone(game);
        if (have.Contains("Charm")) Charm(game);
        Stone(game, P1, "Rock");
        for (var i = 0; i < 4; i++) Foe(game);
        Say(game, "target", "Foe");
        Way(game, "Banish into Fable", "{4}{W}{U}", null);
        Assert.Equal((times, times), (Hand(game, P1), Tokens(game).Count));
        Assert.Equal("2/2 White Creature Knight", Looks(game, Tokens(game)[0].Id));
        Assert.True(Has(game, Tokens(game)[0].Id, "Vigilance"));
    }

    [Fact]
    public void Banish_into_Fable_is_not_copied_when_it_is_cast_from_the_graveyard()
    {
        var game = Start(new Do("Banish into Fable|Foe"));
        Stone(game); Charm(game);
        for (var i = 0; i < 4; i++) Foe(game);
        var it = Grave(game, "Banish into Fable");
        Cast(game, "Snapcaster Mage");
        As(game, it, "{4}{W}{U}");
        Assert.Equal((1, 1, Zone.Exile), (Hand(game, P1), Tokens(game).Count, In(game, it)));
    }

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    public void Etrata_kills_with_the_third_hit_and_hides_in_the_library_again(int earlier, bool token, bool lost)
    {
        var game = Start();
        var it = Play(game, "Etrata, the Silencer", "{2}{U}{B}");
        for (var i = 0; i < earlier; i++) Count(game, Exiled(game, Body("Gone"), P1), "hit", 1);
        Exiled(game, Body("Other"), P1);
        Count(game, Exiled(game, Body("Own")), "hit", 1);
        var foe = token ? Token(game, P1, "Foe") : Foe(game);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(lost, game.State.Player(P1).Lost);
        if (!lost) Assert.Equal((Zone.Library, true), (In(game, it), Shuffled(game)));
        if (!token) Assert.Equal((Zone.Exile, 1), (In(game, foe), Counters(game, foe, "hit")));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Etrata_stays_where_that_player_has_no_creature_and_a_card_counts_for_its_owner()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Etrata, the Silencer");
        Raid(game, it);
        Assert.Equal(Zone.Battlefield, In(game, it));
        for (var i = 0; i < 2; i++) Count(game, Exiled(game, Body("Gone"), P1), "hit", 1);
        var mine = Mine(game);
        Give(game, mine, P1);
        game.Emit(new Untapped(it));
        Raid(game, it);
        Assert.Equal((Zone.Exile, 1, false, Zone.Library), (In(game, mine), Counters(game, mine, "hit"), game.State.Player(P1).Lost, In(game, it)));
    }

    [Fact]
    public void Marina_Vendrells_Grimoire_trades_life_for_cards_and_keeps_you_alive_while_you_hold_one()
    {
        var game = Start();
        game.ChangeLife(P0, -17, "test");
        var it = Play(game, "Marina Vendrell's Grimoire", "{5}{U}");
        Assert.Equal(5, Hand(game));
        Gain(game, 4);
        Assert.Equal((7, 9), (Life(game), Hand(game)));
        Turn(game, P1);
        Assert.Equal(9, Hand(game));
        Hit(game, Foe(game), P0, 8);
        Assert.Equal((-1, 1, false), (Life(game), Hand(game), game.State.Over));
        Gain(game, -3, P1);
        Assert.Equal(1, Hand(game));
        Gain(game, -1);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Marina_Vendrells_Grimoire_draws_nothing_uncast_and_its_loss_is_yours_at_no_life()
    {
        var game = Start();
        var it = Enter(game, "Marina Vendrell's Grimoire");
        Assert.Equal(0, Hand(game));
        game.Draw(P0, 25);
        Gain(game, -20);
        Assert.Equal((0, 5, false), (Life(game), Hand(game), game.State.Over));
        Dies(game, it);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Lost_Monarch_of_Ifnir_afflicts_with_every_Zombie_and_finds_a_creature_after_a_Zombies_hit()
    {
        var game = Start(new Do("Old"));
        var it = Play(game, "Lost Monarch of Ifnir", "{3}{B}");
        var (zombie, bear) = (Mine(game, name: "Shambler", type: "Zombie"), Mine(game));
        var (a, b, c) = (Foe(game, 1, 9), Foe(game, 1, 9), Foe(game, 1, 9));
        var old = Grave(game, Body("Old"));
        Declare(game, it, zombie, bear);
        Blocks(game, (a, it), (b, zombie), (c, bear));
        Assert.Equal("20:14", Lives(game));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((Zone.Graveyard, 1), (In(game, old), Buried(game)));
        Turn(game, P1);
        Turn(game, P0);
        Deck(game, "Ox:3 Rune:1:Sorcery Forest Cow:2");
        Declare(game, zombie);
        Blocks(game);
        Strike(game);
        Assert.Equal(1, Buried(game));
        Go(game, Step.Main2);
        Assert.Equal(("Forest,Ox,Rune", "Old", "Cow"), (GraveOf(game), HandOf(game), Tops(game, 1)));
        Assert.Equal("Old,Ox", Offer(game));
    }

    [Fact]
    public void Lost_Monarch_of_Ifnir_takes_only_a_Zombies_damage_and_only_in_the_second_main_phase_of_yours()
    {
        var game = Start();
        Put(game, "Lost Monarch of Ifnir");
        var (bear, foe) = (Mine(game), Foe(game, type: "Zombie"));
        Grave(game, Body("Old"));
        Raid(game, bear);
        Go(game, Step.Main2);
        Assert.Equal("Old", GraveOf(game));
        Turn(game, P1);
        Raid(game, foe);
        Go(game, Step.Main2);
        Assert.Equal(("Old", "18:18"), (GraveOf(game), Lives(game)));
    }

    [Theory]
    [InlineData(1, "FirstStrike")]
    [InlineData(2, "DoubleStrike")]
    [InlineData(4, "DoubleStrike")]
    public void Urdnan_gives_an_attacker_with_a_counter_first_strike_and_double_strike_with_two(int counters, string keyword)
    {
        var game = Start(new Do("Mine"));
        var (mine, bare, home) = (Mine(game), Mine(game, name: "Bare"), Mine(game, name: "Home"));
        var it = Play(game, "Urdnan, Dromoka Warrior", "{1}{W}");
        Assert.Equal("1/1 3/3", PTs(game, it, mine));
        Count(game, mine, "+1/+1", counters - 1);
        Count(game, home, "+1/+1", 1);
        Declare(game, mine, bare);
        Assert.Equal((keyword, ""), (Kw(game, mine), Kw(game, bare)));
        if (Offer(game, "attacking") is { } offered) Assert.Equal("Mine", offered);
        Turn(game, P1);
        Assert.Equal("", Kw(game, mine));
    }

    [Theory]
    [InlineData(6, 7, 0)]
    [InlineData(7, 0, 8)]
    [InlineData(9, 0, 8)]
    public void Replicating_Ring_makes_eight_rings_with_its_eighth_night_counter(int had, int left, int rings)
    {
        var game = Start();
        var it = Play(game, "Replicating Ring", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Count(game, it, "night", had);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(had, Counters(game, it, "night"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((left, rings), (Counters(game, it, "night"), Tokens(game).Count));
        foreach (var ring in Tokens(game))
            Assert.Equal(("Replicated Ring", "Colorless Artifact", "Snow", "BGRUW"), (ring.Card.Name, Looks(game, ring.Id), string.Join(",", ring.Card.Supertypes), TapsFor(game, ring.Id)));
    }

    [Fact]
    public void Cursed_Recording_copies_the_next_instant_or_sorcery_and_burns_you_with_the_seventh()
    {
        var game = Start(new Do("P1"));
        Gain(game, 5);
        var it = Play(game, "Cursed Recording", "{2}{R}{R}");
        As(game, Body("Ox"), "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal(0, Counters(game, it, "time"));
        Pay(game, it, "{T}");
        As(game, Body("Ox"), "{1}{G}");
        As(game, "Shock", "{R}");
        Assert.Equal((1, "25:16"), (Counters(game, it, "time"), Lives(game)));
        As(game, "Shock", "{R}");
        Assert.Equal((2, "25:14"), (Counters(game, it, "time"), Lives(game)));
        for (var i = 3; i < 7; i++) Spell(game, "{1}", i % 2 == 0 ? "Instant" : "Sorcery");
        Assert.Equal((6, "25:14"), (Counters(game, it, "time"), Lives(game)));
        Spell(game, "{1}");
        Assert.Equal((0, "5:14"), (Counters(game, it, "time"), Lives(game)));
    }

    [Fact]
    public void Cursed_Recordings_copy_may_have_another_target_and_waits_no_longer_than_the_turn()
    {
        var game = Start(new Do("Foe"));
        Of(game).Fresh = true;
        var it = Put(game, "Cursed Recording");
        ObjectId[] foes = [Foe(game), Foe(game)];
        Use(game, it, "copy");
        Say(game, "", "Foe");
        As(game, "Shock", "{R}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, foes));
        Foe(game); Foe(game);
        Turn(game, P1);
        Turn(game, P0);
        Use(game, it, "copy");
        Turn(game, P1);
        As(game, "Shock", "{R}");
        Assert.Equal(1, On(game, "Foe", P1));
    }

    [Fact]
    public void Darigaaz_Reincarnated_is_exiled_with_three_eggs_and_hatches_in_your_third_upkeep()
    {
        var game = Start();
        var it = Play(game, "Darigaaz Reincarnated", "{4}{B}{R}{G}");
        Assert.Equal("7/7 Flying,Haste,Trample", Is(game, it));
        game.DestroyTogether([it]);
        Settle(game);
        Assert.Equal((Zone.Exile, 3, ""), (In(game, it), Counters(game, it, "egg"), GraveOf(game)));
        for (var i = 2; i >= 1; i--)
        {
            Turn(game, P1, Step.Upkeep);
            Assert.Equal(i + 1, Counters(game, it, "egg"));
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((Zone.Exile, i), (In(game, it), Counters(game, it, "egg")));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 0, P0), (In(game, it), Counters(game, it, "egg"), game.State.Object(it).Controller));
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(0, Counters(game, it, "egg"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(1, true, "P0")]
    [InlineData(-1, true, "P1")]
    [InlineData(0, true, "")]
    [InlineData(1, false, "")]
    public void Celestial_Convergence_ends_the_game_with_its_last_counter_for_whoever_has_the_most_life(int ahead, bool last, string winner)
    {
        var game = Start();
        var it = Play(game, "Celestial Convergence", "{2}{W}{W}");
        Assert.Equal(7, Counters(game, it, "omen"));
        Count(game, it, "omen", last ? -6 : -5);
        Gain(game, ahead);
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((last, winner, last ? 0 : 1), (game.State.Over, game.State.Winner is { } who ? "P" + who.Value : "", Counters(game, it, "omen")));
    }

    [Theory]
    [InlineData("P1", true, 0, 10)]
    [InlineData("P0|P1", true, 10, 10)]
    [InlineData("P1", false, 0, 2)]
    [InlineData("P0|P1", false, 2, 2)]
    [InlineData("none", true, 0, 0)]
    public void Court_of_Cunning_mills_two_cards_or_ten_for_the_monarch_from_each_player_you_like(string targets, bool monarch, int mine, int theirs)
    {
        var game = Start();
        Say(game, "target", targets);
        Play(game, "Court of Cunning", "{1}{U}{U}");
        Assert.Equal(P0, game.State.Monarch);
        Turn(game, P1, Step.Upkeep);
        if (!monarch) Raid(game, Foe(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((monarch ? P0 : P1, mine, theirs), (game.State.Monarch, Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 2)]
    public void Anduril_Narsil_Reforged_grows_all_your_creatures_and_twice_as_much_with_the_blessing(int lands, int counters)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, "Forest");
        foreach (var land in Copies(game, "Forest")) game.Emit(new Tapped(land));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Andúril, Narsil Reforged", "{2}");
        Assert.Equal(lands == 7, game.P0().CitysBlessing);
        Of(game).Picks["equip"] = "Mine";
        Say(game, "target", "Mine");
        Pay(game, it, "{3}", "equip");
        Assert.Equal(mine, On(game, it));
        if (lands == 7) Dies(game, Copies(game, "Forest")[0]);
        Declare(game, mine);
        Assert.Equal($"{counters},{counters},0", Counted(game, "+1/+1", mine, other, foe));
        game.Emit(new CombatEnded());
        Declare(game, other);
        Assert.Equal($"{counters},{counters},0", Counted(game, "+1/+1", mine, other, foe));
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

    [Theory]
    [InlineData("Ox:4", 7, "20:20", "")]
    [InlineData("Ox:4", 9, "24:16", "Ox")]
    [InlineData("Island", 9, "20:20", "Island")]
    public void Twilight_Prophet_drains_for_the_card_revealed_with_the_blessing(string top, int lands, string lives, string hand)
    {
        var game = Start();
        Lands(game, lands);
        foreach (var land in Copies(game, "Forest")) game.Emit(new Tapped(land));
        var it = Play(game, "Twilight Prophet", "{2}{B}{B}");
        Assert.Equal(("2/4", true, lands == 9), (PT(game, it), Has(game, it, "Flying"), game.P0().CitysBlessing));
        if (lands == 9) Dies(game, Copies(game, "Forest")[0]);
        Deck(game, top);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("20:20", Lives(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, hand), (Lives(game), HandOf(game)));
    }

    [Fact]
    public void Nahiri_Forged_in_Fury_gives_a_card_for_each_equipped_attacker_and_Equipment_for_nothing()
    {
        var game = Start();
        var (one, two, bare) = (Mine(game), Mine(game), Mine(game, name: "Bare"));
        Wear(game, "Short Sword", one); Wear(game, "Short Sword", one); Wear(game, "Short Sword", two);
        var it = Play(game, "Nahiri, Forged in Fury", "{1}{R}{W}");
        Assert.Equal("5/4", PT(game, it));
        var cards = Deck(game, "Ox:2 Island Cow:1");
        var sword = Top(game, "Whispersilk Cloak");
        Declare(game, one, two, bare);
        Assert.Equal(("Ox,Whispersilk Cloak", "Island"), (ExileOf(game), Tops(game, 1)));
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((false, true, true), (Playable(game, cards[0], "{1}"), Playable(game, cards[0], "{2}"), Playable(game, sword)));
        As(game, sword, "");
        Assert.Equal(Zone.Battlefield, In(game, sword));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, cards[0], "{2}"));
        Declare(game, two);
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Assert.True(Playable(game, cards[1]));
        Land(game, cards[1]);
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
    }

    [Theory]
    [InlineData("Forest", false, "20:20", true)]
    [InlineData("Forest", true, "20:20", true)]
    [InlineData("Ox", false, "22:18", false)]
    [InlineData("Ox", true, "22:18", false)]
    public void Klothys_eats_a_card_of_a_graveyard_in_your_first_main_phase_for_mana_or_life(string card, bool theirs, string lives, bool mana)
    {
        var game = Start(new Do(says: "G"));
        var it = Play(game, "Klothys, God of Destiny", "{1}{R}{G}");
        Assert.Equal((false, true), (Now(game, it).IsCreature, Has(game, it, "Indestructible")));
        var eaten = Grave(game, card == "Ox" ? Body("Ox") : Named(card), theirs ? P1 : P0);
        Go(game, Step.Main2);
        Turn(game, P1, Step.Main1);
        Assert.Equal(Zone.Graveyard, In(game, eaten));
        var before = game.Log.OfType<ManaAdded>().Count();
        Turn(game, P0, Step.Main1);
        var made = game.Log.OfType<ManaAdded>().Skip(before).ToList();
        Assert.Equal((Zone.Exile, lives, mana ? 1 : 0), (In(game, eaten), Lives(game), made.Sum(x => x.Amount)));
        if (mana) Assert.Equal((P0, Color.Green), (made[0].Player, made[0].Color));
        var later = Grave(game, "Ox" == card ? Body("Cow") : Named("Island"));
        Go(game, Step.Main2);
        Assert.Equal(Zone.Graveyard, In(game, later));
    }

    [Fact]
    public void Klothys_is_a_creature_at_seven_devotion()
    {
        var game = Start();
        var it = Put(game, "Klothys, God of Destiny");
        Charm(game, cost: "{R}{R}{G}{G}");
        Charm(game, P1, cost: "{R}{R}{G}{G}");
        Assert.False(Now(game, it).IsCreature);
        Charm(game, cost: "{W}{U}{R}{2}");
        Assert.Equal((true, "4/5"), (Now(game, it).IsCreature, PT(game, it)));
    }

    [Theory]
    [InlineData("Ox:3", true, "20:17", "Ox", "")]
    [InlineData("Ox:3", false, "20:20", "", "Ox")]
    [InlineData("Island", true, "20:20", "Island", "")]
    public void Sin_Prodder_gives_you_the_card_unless_the_opponent_takes_its_mana_value_in_damage(string top, bool yes, string lives, string grave, string hand)
    {
        var game = Start(second: new Do(yes: yes));
        var it = Play(game, "Sin Prodder", "{2}{R}");
        Assert.Equal("3/2 Menace", Is(game, it));
        Deck(game, top);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((lives, grave, hand), (Lives(game), GraveOf(game), HandOf(game)));
    }

    [Theory]
    [InlineData("yes", true)]
    [InlineData("no", false)]
    public void Dermoplasm_turned_up_may_make_way_for_another_creature_with_morph(string answer, bool swapped)
    {
        var game = Start(new Do("Battering Craghorn|Ox"));
        Say(game, "", answer);
        var it = Way(game, "Dermoplasm", "{3}", "face down");
        Assert.Equal("2/2", PT(game, it));
        var (horn, ox) = (Held(game, "Battering Craghorn"), Held(game, Body("Ox")));
        Say(game, "choose", "Battering Craghorn|Ox");
        Unmask(game, it, "{2}{U}{U}");
        Assert.Equal((swapped ? Zone.Hand : Zone.Battlefield, swapped ? Zone.Battlefield : Zone.Hand, Zone.Hand), (In(game, it), In(game, horn), In(game, ox)));
        if (swapped) Assert.Equal(("3/1", false), (PT(game, horn), game.State.Object(horn).FaceDown));
        else Assert.Equal("1/1 Flying", Is(game, it));
    }

    [Fact]
    public void Dermoplasm_stays_where_you_hold_no_creature_with_morph()
    {
        var game = Start();
        var it = Way(game, "Dermoplasm", "{3}", "face down");
        Held(game, Body("Ox"));
        Unmask(game, it, "{2}{U}{U}");
        Assert.Equal((Zone.Battlefield, "Ox"), (In(game, it), HandOf(game)));
    }

    [Theory]
    [InlineData("{1}{W}", "4/5 3/3 3/3 2/2 2/2", 0)]
    [InlineData("{1}{R}", "4/5 3/3 3/3 2/2 2/2", 0)]
    [InlineData("{1}{G}", "4/5 2/2 2/2 2/2 2/2", 2)]
    public void Agrus_Kos_shares_an_ability_that_targets_him_alone_for_a_red_or_white_mana(string mana, string sizes, int left)
    {
        var game = Start(new Do("Agrus Kos, Eternal Soldier"));
        var it = Play(game, "Agrus Kos, Eternal Soldier", "{3}{W}");
        Assert.Equal("3/4 Vigilance", Is(game, it));
        var (one, two, safe, foe) = (Mine(game), Mine(game), Mine(game, keywords: "Shroud"), Foe(game));
        var warden = Put(game, "Ghost Warden", P1);
        Pool(game, mana);
        game.Take(Abilities(game, warden, P1).Single(), P1);
        Of(game, P1);
        Settle(game);
        Assert.Equal((sizes, left), (PTs(game, it, one, two, safe, foe), game.P0().Pool.Total));
    }

    [Fact]
    public void Agrus_Kos_needs_an_ability_not_a_spell_and_to_be_its_only_target()
    {
        var game = Start(new Do("Agrus Kos, Eternal Soldier"));
        var it = Put(game, "Agrus Kos, Eternal Soldier");
        var mine = Mine(game);
        As(game, "Giant Growth", "{G}");
        Mana(game);
        Assert.Equal("6/7 2/2", PTs(game, it, mine));
        Say(game, "target", "Mine");
        Use(game, Put(game, "Ghost Warden"));
        Assert.Equal("6/7 3/3", PTs(game, it, mine));
    }

    [Fact]
    public void Myrkul_makes_enchantments_of_your_dead()
    {
        var game = Start();
        var it = Play(game, "Myrkul, Lord of Bones", "{4}{W}{B}{G}");
        Assert.Equal("7/5", PT(game, it));
        var marshal = Put(game, "Benalish Marshal");
        Dies(game, Foe(game));
        Dies(game, Token(game));
        Assert.Empty(Tokens(game));
        Dies(game, marshal);
        var token = Tokens(game).Single();
        Assert.Equal((Zone.Exile, "Benalish Marshal", "White Enchantment", "8/6"), (In(game, marshal), token.Card.Name, Looks(game, token.Id), PT(game, it)));
        var stolen = Foe(game);
        Give(game, stolen, P0);
        Dies(game, stolen);
        Assert.Equal((Zone.Exile, 2, "Green Enchantment"), (In(game, stolen), Tokens(game).Count, Looks(game, Tokens(game)[1].Id)));
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(10, true)]
    public void Myrkul_and_Bane_are_indestructible_at_half_your_starting_life(int life, bool has)
    {
        var game = Start(new Do(yes: false));
        foreach (var name in new[] { "Myrkul, Lord of Bones", "Bane, Lord of Darkness" })
        {
            var it = Put(game, name);
            game.ChangeLife(P0, life - Life(game), "test");
            Assert.Equal(has, Has(game, it, "Indestructible"));
            var mine = Mine(game);
            Dies(game, mine);
            Assert.Equal((Zone.Graveyard, 0), (In(game, mine), Tokens(game).Count));
            Dies(game, it);
        }
    }

    [Fact]
    public void Timothar_turns_each_Vampire_into_a_Bat_that_brings_that_one_back()
    {
        var game = Start();
        var it = Play(game, "Timothar, Baron of Bats", "{4}{B}{B}");
        var (one, two, bear) = (Mine(game, 3, 3, "Ada", "Vampire"), Mine(game, 4, 4, "Bela", "Vampire"), Mine(game));
        Pool(game, "{1}");
        Dies(game, bear);
        Assert.Empty(Tokens(game));
        Dies(game, one);
        var bat = Tokens(game).Single().Id;
        Assert.Equal((Zone.Exile, "1/1 Black Creature Bat", true, 0), (In(game, one), Looks(game, bat), Has(game, bat, "Flying"), game.P0().Pool.Total));
        Dies(game, two);
        Assert.Equal((Zone.Graveyard, 1), (In(game, two), Tokens(game).Count));
        game.MoveToZone(two, Zone.Battlefield);
        Pool(game, "{1}");
        Dies(game, two);
        Assert.Equal((Zone.Exile, 2), (In(game, two), Tokens(game).Count));
        Dies(game, it);
        game.Emit(new SummoningSicknessCleared(P0));
        Raid(game, bat);
        Assert.Equal((Zone.Battlefield, true, Zone.Exile, 1, "20:19"), (In(game, one), Tapped(game, one), In(game, two), Tokens(game).Count, Lives(game)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    public void Timothar_has_ward_for_a_discarded_card(int held, int damage)
    {
        var game = Start(second: new Do("Timothar, Baron of Bats"));
        var it = Put(game, "Timothar, Baron of Bats");
        for (var i = 0; i < held; i++) Held(game, "Plains", P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((damage, 0), (Damage(game, it), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Ox:2", true, 2, "3/3", 0)]
    [InlineData("Ox:2", false, 2, "2/2", 1)]
    [InlineData("Ox:3", true, 2, "2/2", 1)]
    [InlineData("Island", true, 2, "2/2", 1)]
    public void Vaan_may_cast_the_top_card_of_the_player_hit_or_gets_a_Treasure(string top, bool yes, int lands, string size, int treasures)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Vaan, Street Thief", "{2}{R}");
        var (pirate, bear) = (Mine(game, type: "Pirate"), Mine(game));
        Deck(game, top + " Cow:1", P1);
        Lands(game, lands);
        Raid(game, it, pirate, bear);
        Assert.Equal((size, size, "2/2", treasures, "Cow"), (PT(game, it), PT(game, pirate), PT(game, bear), On(game, "Treasure"), Tops(game, 1, P1)));
        Assert.Equal(size == "3/3" ? 1 : 0, On(game, "Ox"));
        Assert.Equal(14, Life(game, P1));
        Spell(game, "{1}");
        Assert.Equal(size, PT(game, it));
    }

    [Fact]
    public void Vaan_sees_Scouts_Pirates_and_Rogues_alone()
    {
        var game = Start();
        Put(game, "Vaan, Street Thief");
        Raid(game, Mine(game));
        Assert.Equal((0, ""), (On(game, "Treasure"), ExileOf(game, P1)));
    }

    [Fact]
    public void Cyclone_blows_harder_each_upkeep_as_long_as_you_pay_green_for_each_counter()
    {
        var game = Start();
        var (it, mine, foe) = (Play(game, "Cyclone", "{2}{G}{G}"), Mine(game, 1, 9), Foe(game, 1, 9));
        Lands(game, 2);
        Put(game, "Mountain");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "wind"));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((1, "19:19", 1, 1), (Counters(game, it, "wind"), Lives(game), Damage(game, mine), Damage(game, foe)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((2, "17:17", 2, 2), (Counters(game, it, "wind"), Lives(game), Damage(game, mine), Damage(game, foe)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "17:17", 0), (In(game, it), Lives(game), Damage(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Next_of_Kin_finds_a_smaller_creature_in_hand_and_follows_it_at_the_end_step(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game, cost: "{2}{G}");
        var it = Play(game, "Next of Kin", "{2}{G}");
        Assert.Equal(mine, On(game, it));
        var (ox, cow) = (Held(game, Body("Ox")), Held(game, Body("Cow", cost: "{2}{G}")));
        Say(game, "choose", "Cow|Ox");
        Dies(game, mine);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, Zone.Hand, Zone.Graveyard), (In(game, ox), In(game, cow), In(game, it)));
        Turn(game, P1, Step.End);
        Assert.Equal(yes ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (yes) Assert.Equal(ox, On(game, it));
    }

    [Fact]
    public void Next_of_Kin_stays_dead_when_the_creature_it_would_follow_is_gone()
    {
        var game = Start();
        var mine = Mine(game, cost: "{2}{G}");
        var it = Wear(game, "Next of Kin", mine);
        var ox = Held(game, Body("Ox"));
        Dies(game, mine);
        Dies(game, ox);
        Go(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(1, 1)]
    public void The_Gitrog_eats_a_creature_that_saddled_it_for_as_many_cards_and_lands_as_its_power(int power, int lands)
    {
        var game = Start(new Do("Rider|Forest"));
        Deck(game, "Forest Ox:3 Forest Forest Forest");
        Held(game, "Forest"); Held(game, "Forest");
        Mine(game, 5, 5, "Other");
        var ox = Put(game, "Bulwark Ox");
        var (rider, groom) = (Mine(game, power, 2, "Rider"), Mine(game, 1, 1, "Groom"));
        var it = Play(game, "The Gitrog, Ravenous Ride", "{3}{B}{G}");
        Assert.Equal("6/5 Haste,Trample", Is(game, it));
        Say(game, "saddle", "Groom");
        Pay(game, ox, "", "saddle");
        Say(game, "saddle", "Rider");
        Pay(game, it, "", "saddle");
        Say(game, "sacrifice", "Groom|Other|Rider");
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 14), (In(game, rider), In(game, groom), Life(game, P1)));
        Assert.Equal((lands, lands), (On(game, "Forest"), Copies(game, "Forest").Count(x => Tapped(game, x))));
        Assert.Equal(2 + power - lands, Hand(game));
    }

    [Fact]
    public void The_Gitrog_unsaddled_has_nothing_to_eat()
    {
        var game = Start();
        var it = Put(game, "The Gitrog, Ravenous Ride");
        var mine = Mine(game);
        Raid(game, it);
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("Ox:3", true, "20:17", Zone.Battlefield)]
    [InlineData("Ox:3", false, "20:20", Zone.Exile)]
    [InlineData("Island", true, "20:20", Zone.Exile)]
    public void Kefka_plays_with_a_card_of_their_graveyard_and_its_owner_pays_for_it_in_life(string card, bool yes, string lives, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Kefka, Dancing Mad", "{5}{B}{R}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Indestructible")));
        var their = Deck(game, card, P1)[0];
        game.MoveToZone(their, Zone.Graveyard);
        var mine = Grave(game, Body("Mine"));
        Go(game, Step.End);
        Assert.Equal((zone, lives, Zone.Graveyard), (In(game, their), Lives(game), In(game, mine)));
        if (zone == Zone.Battlefield) Assert.Equal(P0, game.State.Object(their).Controller);
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
        var (a, b) = (Grave(game, "Plains", P1), Grave(game, "Plains", P1));
        Go(game, Step.End);
        Assert.Equal("Graveyard,Graveyard", Zones(game, a, b));
        Turn(game, P0, Step.End);
        Assert.Equal(1, new[] { a, b }.Count(x => In(game, x) == Zone.Exile));
    }

    [Theory]
    [InlineData("Stone", true, "20:20", 0, Zone.Graveyard)]
    [InlineData("Beast", true, "20:20", 0, Zone.Graveyard)]
    [InlineData("Stone", false, "20:18", 1, Zone.Battlefield)]
    [InlineData("Charm", true, "20:18", 1, Zone.Battlefield)]
    public void Braids_Arisen_Nightmare_asks_the_opponent_for_a_permanent_sharing_a_type_with_yours(string theirs, bool yes, string lives, int cards, Zone zone)
    {
        var game = Start(new Do("Golem"), new Do(theirs, yes: yes));
        var it = Play(game, "Braids, Arisen Nightmare", "{1}{B}{B}");
        Assert.Equal("3/3", PT(game, it));
        var golem = Put(game, Golem(), P0);
        var their = theirs switch { "Stone" => Stone(game, P1), "Beast" => Foe(game, name: "Beast"), _ => Charm(game, P1) };
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, lives, cards, zone), (In(game, golem), Lives(game), Hand(game), In(game, their)));
    }

    [Fact]
    public void Braids_Arisen_Nightmare_may_be_let_go_hungry()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Braids, Arisen Nightmare");
        Go(game, Step.End);
        Assert.Equal(("20:20", 0), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData(true, 2, 17)]
    [InlineData(false, 0, 17)]
    public void Living_Lore_is_as_large_as_the_spell_it_keeps_and_may_become_it(bool yes, int cards, int life)
    {
        var game = Start(new Do("Divination", yes: yes));
        var lore = Grave(game, "Divination");
        Grave(game, Body("Ox"));
        var it = Play(game, "Living Lore", "{3}{U}");
        Assert.Equal(("3/3", Zone.Exile, 0), (PT(game, it), In(game, lore), Hand(game)));
        Raid(game, it);
        Assert.Equal((cards, $"20:{life}"), (Hand(game), Lives(game)));
        Assert.Equal(yes ? "Graveyard,Graveyard" : "Battlefield,Exile", Zones(game, it, lore));
    }

    [Fact]
    public void Living_Lore_dies_without_a_spell_and_acts_on_damage_to_a_creature_too()
    {
        var game = Start(new Do("Divination"));
        Grave(game, Body("Ox"));
        var it = Play(game, "Living Lore", "{3}{U}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Grave(game, "Divination");
        it = Play(game, "Living Lore", "{3}{U}");
        var foe = Foe(game, 1, 9);
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal((Zone.Graveyard, 2, 3), (In(game, it), Hand(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("yes", "3/2", false)]
    [InlineData("no", "2/1", true)]
    public void Black_Widow_Super_Spy_grows_or_casts_their_next_nonland_card_this_turn(string grow, string size, bool castable)
    {
        var game = Start();
        Say(game, "counter", grow);
        var it = Play(game, "Black Widow, Super Spy", "{1}{B}");
        Assert.Equal("2/1 Menace", Is(game, it));
        var ox = Top(game, Body("Ox", cost: "{1}{W}{W}"), P1);
        Deck(game, "Island Island", P1);
        Raid(game, it);
        Assert.Equal((size, "Island,Island,Ox"), (PT(game, it), ExileOf(game, P1)));
        Go(game, Step.Main2);
        Assert.Equal((castable, false), (Playable(game, ox, "{R}{R}{1}"), Playable(game, ox, "{R}{R}")));
        if (castable) As(game, ox, "{R}{R}{1}");
        Assert.Equal(castable ? Zone.Battlefield : Zone.Exile, In(game, ox));
        if (castable) return;
        Assert.False(Playable(game, game.State.Player(P1).Exile.First(x => x != ox)));
    }

    [Fact]
    public void Black_Widow_Super_Spys_card_is_lost_with_the_turn()
    {
        var game = Start();
        Say(game, "counter", "no");
        var ox = Top(game, Thing("Ox", "{1}", "Instant"), P1);
        Raid(game, Put(game, "Black Widow, Super Spy"));
        Assert.True(Playable(game, ox, "{R}"));
        Turn(game, P1);
        Assert.False(Playable(game, ox, "{R}"));
    }

    [Theory]
    [InlineData("Plains Ox:3 Cow:4", "Ox", "Ox,Plains", "Ox", "1/1")]
    [InlineData("Plains Ox:3 Cow:4", "Plains", "Ox,Plains", "Plains", "1/1")]
    [InlineData("Plains Ox:3 Cow:4", "", "", "", "2/2")]
    [InlineData("Island Rune:1:Sorcery Cow:4", "Cow", null, "", "2/2")]
    public void Airlift_Chaplain_takes_a_Plains_or_a_small_creature_from_the_cards_milled_or_grows(string top, string pick, string offered, string hand, string size)
    {
        var game = Start(new Do(pick, yes: pick != ""));
        Grave(game, Body("Old"));
        Deck(game, top + " Yak:1");
        var it = Play(game, "Airlift Chaplain", "{2}{W}");
        Assert.Equal((hand, $"{size} Flying", "Yak"), (HandOf(game), Is(game, it), Tops(game, 1)));
        Assert.Equal(hand == "" ? 4 : 3, Buried(game));
        if (pick != "") Assert.Equal(offered, Offer(game));
    }

    [Theory]
    [InlineData(3, false, true, "4/3", 0)]
    [InlineData(2, false, true, "2/1", 2)]
    [InlineData(2, true, true, "4/3", 2)]
    [InlineData(3, false, false, "2/1", 3)]
    public void Bushy_Bodyguard_may_forage_for_two_counters(int cards, bool food, bool yes, string size, int left)
    {
        var game = Start(new Do(yes: yes, no: "offspring"));
        for (var i = 0; i < cards; i++) Grave(game, "Forest");
        var pie = food ? Put(game, Food(), P0) : default;
        var it = Play(game, "Bushy Bodyguard", "{1}{G}");
        Assert.Equal((size, left + (food ? 1 : 0)), (PT(game, it), Buried(game)));
        if (food) Assert.Equal(Zone.Graveyard, In(game, pie));
    }

    [Fact]
    public void Bushy_Bodyguard_has_offspring_that_forages_too()
    {
        var game = Start();
        for (var i = 0; i < 6; i++) Grave(game, "Forest");
        var it = As(game, "Bushy Bodyguard", "{3}{G}");
        Assert.Equal(("4/3", "3/3 Green Creature Squirrel Warrior", 0), (PT(game, it), Looks(game, Tokens(game).Single().Id), Buried(game)));
    }

    [Theory]
    [InlineData("Shock", "Mountain", true, "3/3", 18, Zone.Exile)]
    [InlineData("Shock", "Mountain", false, "2/2", 20, Zone.Graveyard)]
    [InlineData("Shock", "Forest", true, "2/2", 20, Zone.Graveyard)]
    [InlineData("Lava Spike", "Mountain", true, "3/3", 17, Zone.Exile)]
    [InlineData("Divination", "Island", true, "2/2", 20, Zone.Graveyard)]
    public void Helmut_Zemo_casts_a_spell_no_dearer_than_his_power_from_the_graveyard(string spell, string land, bool yes, string size, int life, Zone zone)
    {
        var game = Start(new Do($"{spell}|P1", yes: yes));
        var it = Play(game, "Helmut Zemo, Mastermind", "{2}{U}");
        Lands(game, 3, land);
        var card = Grave(game, spell);
        Declare(game, it);
        Assert.Equal((size, life, zone), (PT(game, it), Life(game, P1), In(game, card)));
        As(game, "Shock", "{R}");
        Assert.Contains("Shock", GraveOf(game));
    }

    [Fact]
    public void Kheru_Lich_Lord_borrows_a_creature_from_your_graveyard_until_your_next_end_step()
    {
        var game = Start();
        var it = Play(game, "Kheru Lich Lord", "{3}{B}{G}{U}");
        Assert.Equal("4/4", PT(game, it));
        Lands(game, 3, "Swamp");
        var (ox, _) = (Grave(game, Body("Ox")), Grave(game, "Shock"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("2/2 Flying,Haste,Trample", "TTT"), (Is(game, ox), Turned(game, [.. Copies(game, "Swamp")])));
        Go(game, Step.End);
        Assert.Equal((Zone.Exile, "Shock"), (In(game, ox), GraveOf(game)));
        var cow = Grave(game, Body("Cow"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, cow));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, cow));
        game.MoveToZone(cow, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, cow));
        var other = Mine(game);
        Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gyrus_has_a_counter_for_each_mana_and_brings_a_smaller_creature_for_a_combat(bool comes)
    {
        var game = Start(new Do("Yak|Ox", yes: comes));
        var it = As(game, "Gyrus, Waker of Corpses", "{2}{B}{R}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("5/5", PT(game, it));
        var (ox, yak) = (Grave(game, Body("Ox", 4, 4)), Grave(game, Body("Yak", 5, 5)));
        Declare(game, it);
        Assert.Equal("Ox", Offer(game, "target"));
        Assert.Equal((comes ? Zone.Exile : Zone.Graveyard, Zone.Graveyard, comes ? 1 : 0), (In(game, ox), In(game, yak), Tokens(game).Count));
        if (comes) Assert.Equal(("4/4", true, true), (PT(game, Tokens(game)[0].Id), Tokens(game)[0].Tapped, Tokens(game)[0].Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal((comes ? 11 : 15, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Gyrus_and_Dyadrine_come_to_nothing_uncast()
    {
        var game = Start();
        Assert.Equal(Zone.Graveyard, In(game, Enter(game, "Gyrus, Waker of Corpses")));
        Assert.Equal("0/1 Trample", Is(game, Enter(game, "Dyadrine, Synthesis Amalgam")));
    }

    [Theory]
    [InlineData(1, true, 3, 1)]
    [InlineData(1, false, 4, 0)]
    [InlineData(0, true, 4, 0)]
    public void Dyadrine_trades_a_counter_of_two_creatures_for_a_card_and_a_Robot(int other, bool yes, int left, int made)
    {
        var game = Start(new Do(yes: yes));
        var it = As(game, "Dyadrine, Synthesis Amalgam", "{2}{G}{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("4/5 Trample", Is(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", other);
        Count(game, foe, "+1/+1", 1);
        Declare(game, mine);
        Assert.Equal(($"{left},{(made > 0 ? 0 : other)},1", made, made), (Counted(game, "+1/+1", it, mine, foe), Hand(game), Tokens(game).Count));
        if (made > 0) Assert.Equal("2/2 Colorless Artifact Creature Robot", Looks(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData("yes", 1, Zone.Hand)]
    [InlineData("no", 0, Zone.Battlefield)]
    public void Bane_draws_or_puts_down_a_creature_no_tougher_than_the_dead_one(string answer, int cards, Zone zone)
    {
        var game = Start(new Do("Tough|Ox"));
        Say(game, "draw", answer, P1);
        var it = Play(game, "Bane, Lord of Darkness", "{1}{W}{U}{B}");
        Assert.Equal("5/2", PT(game, it));
        var (ox, tough) = (Held(game, Body("Ox", 9, 3)), Held(game, Body("Tough", 1, 4)));
        Dies(game, Foe(game, 3, 3));
        Dies(game, Token(game, toughness: 3));
        Assert.Equal(2, Hand(game));
        Dies(game, Mine(game, 1, 3));
        Assert.Equal((zone, Zone.Hand, 1 + (zone == Zone.Hand ? 1 : 0) + cards), (In(game, ox), In(game, tough), Hand(game)));
    }

    [Fact]
    public void Knowledge_Pool_swaps_every_spell_cast_from_a_hand_for_another_in_it()
    {
        var game = Start(new Do("Yak"), new Do("Ox"));
        Deck(game, "Ox:3 Forest Cow:2 Emu:1");
        Deck(game, "Plains Yak:4 Plains Gnu:1", P1);
        Play(game, "Knowledge Pool", "{6}");
        Assert.Equal(("Cow,Forest,Ox", "Plains,Plains,Yak", "Emu", "Gnu"), (ExileOf(game), ExileOf(game, P1), Tops(game, 1), Tops(game, 1, P1)));
        var rune = Spell(game, "{1}", "Sorcery");
        Assert.Equal((Zone.Exile, 1), (In(game, rune), On(game, "Yak")));
        Assert.Equal("Cow,Ox,Yak", Offer(game));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal((1, "Cow,Forest,Trick", "Plains,Plains,Trick"), (On(game, "Ox", P1), ExileOf(game), ExileOf(game, P1)));
    }

    [Fact]
    public void Knowledge_Pool_keeps_a_spell_whose_caster_takes_nothing_for_it_and_lets_one_from_elsewhere_be()
    {
        var game = Start(new Do(yes: false));
        Enter(game, "Knowledge Pool");
        var bolt = Spell(game, "{1}");
        Assert.Equal(Zone.Exile, In(game, bolt));
        Say(game, "target", "Divination");
        var flash = Grave(game, "Deep Analysis");
        Say(game, "target", "P0");
        As(game, flash, "{1}{U}", "with flashback");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("Ox", 20, 20, 1, 0)]
    [InlineData("token", 22, 18, 0, 1)]
    public void Doom_Foretold_takes_a_permanent_each_upkeep_or_ends_in_your_favor(string has, int mine, int theirs, int held, int made)
    {
        var game = Start();
        var it = Play(game, "Doom Foretold", "{2}{W}{B}");
        Put(game, "Plains", P1);
        var their = has == "Ox" ? Foe(game) : Token(game, P1);
        Held(game, "Plains", P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((has == "Ox" ? Zone.Graveyard : Zone.Battlefield, $"{mine}:{theirs}", held), (In(game, their), Lives(game), Hand(game, P1)));
        Assert.Equal((made, made, made == 1 ? Zone.Graveyard : Zone.Battlefield), (Hand(game), Tokens(game).Count, In(game, it)));
        if (made == 1) Assert.Equal(("2/2 White Creature Knight", true), (Looks(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Vigilance")));
    }

    [Fact]
    public void Doom_Foretold_is_what_you_give_it_yourself_when_you_have_nothing_else()
    {
        var game = Start();
        var it = Put(game, "Doom Foretold");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "20:20", 0), (In(game, it), Lives(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("", "Foe|Mine", "Graveyard,Graveyard", 2)]
    [InlineData("", "Foe", "Graveyard,Battlefield", 0)]
    [InlineData("", "Mine", "Battlefield,Graveyard", 2)]
    [InlineData("Indestructible", "Foe|Mine", "Graveyard,Battlefield", 0)]
    public void Demonic_Junker_runs_over_up_to_one_creature_of_each_player(string keywords, string targets, string zones, int counters)
    {
        var game = Start(new Do(targets, few: true));
        Say(game, "target", targets);
        Stone(game); Stone(game); Stone(game, P1);
        var (foe, mine, other) = (Foe(game), Mine(game, keywords: keywords), Foe(game, name: "Other"));
        var it = Play(game, "Demonic Junker", "{4}{B}");
        Assert.Equal((zones, Zone.Battlefield, counters, false), (Zones(game, foe, mine), In(game, other), Counters(game, it), Now(game, it).IsCreature));
        Mine(game);
        Pay(game, it, "", "crew");
        Assert.Equal(counters == 2 ? "6/5" : "4/3", PT(game, it));
    }

    [Theory]
    [InlineData("Ox:3 Rune:1:Sorcery Cow:1", 1)]
    [InlineData("Island Rune:1:Sorcery Plains", 0)]
    public void Anowon_the_Ruin_Thief_mills_for_the_damage_of_your_Rogues_and_draws_for_a_creature_card(string top, int cards)
    {
        var game = Start();
        var it = Play(game, "Anowon, the Ruin Thief", "{2}{U}{B}");
        var (one, two, bear, foe) = (Mine(game, 1, 1, "One", "Rogue"), Mine(game, 0, 1, "Two", "Rogue"), Mine(game), Foe(game, type: "Rogue"));
        Assert.Equal("2/4 2/2 1/2 2/2 2/2", PTs(game, it, one, two, bear, foe));
        Deck(game, top + " Yak:1", P1);
        Raid(game, one, two, bear);
        Assert.Equal((15, 3, "Yak", cards), (Life(game, P1), Buried(game, P1), Tops(game, 1, P1), Hand(game)));
    }

    /// <summary>Has the next dice of this many sides come up so.</summary>
    static void Load(Game game, int sides, params int[] rolls)
    {
        while (true)
        {
            var ahead = game.Rng.Copy();
            if (rolls.All(x => ahead.Next(1, sides + 1) == x)) return;
            game.Rng.Next(1, sides + 1);
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Deceiver_of_Form_shows_a_creature_your_others_may_become_and_may_put_it_on_the_bottom(bool copy, bool bottom)
    {
        var game = Start();
        var it = Held(game, "Deceiver of Form");
        Assert.False(For(game, it, "{W}{W}{U}{B}{R}{G}{G}"));
        As(game, it, "{W}{W}{U}{B}{R}{G}{1}");
        var (mine, other, foe) = (Mine(game), Mine(game, 1, 1), Foe(game));
        Count(game, mine, "+1/+1", 1);
        var wyrm = Top(game, Body("Wyrm", 5, 6, keywords: "Flying"));
        Say(game, "become", copy ? "yes" : "no");
        Say(game, "bottom", bottom ? "yes" : "no");
        Go(game, Step.BeginCombat);
        Assert.Equal(copy ? "8/8; 6/7 Flying; 5/6 Flying; 2/2" : "8/8; 3/3; 1/1; 2/2", Is(game, it, mine, other, foe));
        Assert.Equal(bottom ? wyrm : game.State.Player(P0).Library[0], bottom ? game.State.Player(P0).Library[^1] : wyrm);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("3/3; 1/1", Is(game, mine, other));
    }

    [Fact]
    public void Deceiver_of_Form_changes_nothing_with_a_card_that_is_no_creature_but_may_hide_it()
    {
        var game = Start();
        var (it, mine) = (Put(game, "Deceiver of Form"), Mine(game));
        Deck(game, "Island Cow:2");
        Go(game, Step.BeginCombat);
        Assert.Equal(("2/2", "Mine", "Cow", "Island"), (PT(game, mine), game.State.Object(mine).Card.Name, Tops(game, 1), Bottoms(game, 1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Radiant_Performer_cast_from_the_hand_gives_everyone_a_share_of_a_spell_for_one(bool cast)
    {
        var game = Start(new Do("Shock"), new Do("P0"));
        var (mine, foe, stone) = (Mine(game, 1, 9), Foe(game, 1, 9), Stone(game));
        Turn(game, P1);
        As(game, "Shock", "{R}", by: P1, settle: false);
        var it = cast ? As(game, "Radiant Performer", "{3}{R}{R}", settle: false) : Put(game, "Radiant Performer");
        Settle(game);
        Assert.Equal((cast ? "18:18" : "18:20", cast ? 2 : 0, cast ? 2 : 0), (Lives(game), Damage(game, mine), Damage(game, foe)));
        Assert.Equal((cast ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (In(game, it), In(game, stone)));
    }

    [Fact]
    public void Radiant_Performer_takes_abilities_too_but_nothing_with_two_targets()
    {
        var game = Start(new Do("Ghost Warden"), new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var warden = Put(game, "Ghost Warden", P1);
        game.Take(Abilities(game, warden, P1).Single(), P1);
        var it = As(game, "Radiant Performer", "{3}{R}{R}");
        Assert.Equal("3/3 3/3 3/3 2/2", PTs(game, mine, foe, it, warden));
        Say(game, "target", "Two", P1);
        Foe(game, name: "Two"); Foe(game, name: "Two");
        Turn(game, P1);
        As(game, "Arc Trail", "{1}{R}", by: P1, settle: false);
        Of(game).Offers.Clear();
        As(game, "Radiant Performer", "{3}{R}{R}", settle: false);
        ResolveTop(game);
        Assert.DoesNotContain("Arc Trail", Offer(game) ?? "");
    }

    [Theory]
    [InlineData("Ox:2", true, true, Zone.Battlefield, 0)]
    [InlineData("Ox:2", true, false, Zone.Exile, 2)]
    [InlineData("Ox:3", true, true, Zone.Exile, 2)]
    [InlineData("Ox:1", true, true, Zone.Battlefield, 1)]
    [InlineData("Ox:2", false, true, Zone.Library, 2)]
    public void Amped_Raptor_brings_energy_and_when_cast_a_card_to_spend_it_on(string card, bool cast, bool yes, Zone zone, int energy)
    {
        var game = Start(new Do(yes: yes));
        Deck(game, $"Island {card} Cow:1");
        var it = cast ? Play(game, "Amped Raptor", "{1}{R}") : Enter(game, "Amped Raptor");
        Assert.Equal(("2/1 FirstStrike", zone, energy, cast ? "Cow" : "Island"), (Is(game, it), In(game, Id(game, "Ox")), game.P0().Energy, Tops(game, 1)));
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Rogue", true)]
    [InlineData("Bear", false)]
    public void Earwig_Squad_robs_a_library_of_three_cards_when_it_prowled(string type, bool prowls)
    {
        var game = Start(new Do("Ox|Cow|Rune"));
        Deck(game, "Yak:1 Ox:1 Cow:1 Rune:1:Instant", P1);
        var it = Held(game, "Earwig Squad");
        Assert.False(For(game, it, "{2}{B}", "with prowl"));
        Raid(game, Mine(game, type: type));
        Go(game, Step.Main2);
        Assert.Equal(prowls, For(game, it, "{2}{B}", "with prowl"));
        Assert.False(For(game, it, "{1}{B}", "with prowl"));
        As(game, it, prowls ? "{2}{B}" : "{3}{B}{B}");
        Assert.Equal(("5/3", prowls ? "Cow,Ox,Rune" : "", prowls), (PT(game, it), ExileOf(game, P1), Shuffled(game, P1)));
        Assert.False(prowls && game.State.Object(Id(game, "Ox")).FaceDown);
    }

    [Theory]
    [InlineData("{1}{W}{U}", "")]
    [InlineData("{1}{W}{U}{W}", "Shock")]
    [InlineData("{1}{W}{U}{W}{U}", "Opt,Shock")]
    public void Zethi_exiles_as_many_instants_as_she_was_kicked(string mana, string exiled)
    {
        var game = Start(new Do("Shock|Opt|Divination"));
        Grave(game, "Shock"); Grave(game, "Opt"); Grave(game, "Divination"); Grave(game, "Shock", P1);
        var it = As(game, "Zethi, Arcane Blademaster", mana);
        Assert.Equal(("3/3", exiled, ""), (PT(game, it), ExileOf(game), ExileOf(game, P1)));
        foreach (var id in game.P0().Exile) Assert.Equal(1, Counters(game, id, "kick"));
    }

    [Theory]
    [InlineData(3, 16, "TTU")]
    [InlineData(1, 18, "T")]
    [InlineData(0, 20, "")]
    public void Zethi_lets_you_cast_copies_of_the_kicked_cards_for_their_cost_each_time_she_attacks(int lands, int life, string turned)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Zethi, Arcane Blademaster");
        var (shock, more, bare, theirs) = (Exiled(game, Named("Shock")), Exiled(game, Named("Shock")), Exiled(game, Named("Shock")), Exiled(game, Named("Shock"), P1));
        foreach (var id in new[] { shock, more, theirs }) Count(game, id, "kick", 1);
        Lands(game, lands, "Mountain");
        Declare(game, it);
        Assert.Equal((life, "Exile,Exile,Exile,Exile"), (Life(game, P1), Zones(game, shock, more, bare, theirs)));
        Assert.Equal(turned, string.Concat(Turned(game, [.. Copies(game, "Mountain")]).Order()));
        if (lands != 3) return;
        Assert.Equal((1, 1, 0), (Counters(game, shock, "kick"), Counters(game, more, "kick"), Counters(game, bare, "kick")));
        game.Emit(new CombatEnded());
        foreach (var id in Copies(game, "Mountain").Append(it)) game.Emit(new Untapped(id));
        Declare(game, it);
        Assert.Equal(12, Life(game, P1));
    }

    [Theory]
    [InlineData("{U}", true, 3)]
    [InlineData("{1}", true, 1)]
    [InlineData("{U}", false, 1)]
    public void God_Eternal_Kefnet_copies_the_first_spell_you_draw_each_turn_for_two_less(string mana, bool yes, int hand)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "God-Eternal Kefnet", "{2}{U}{U}");
        Assert.Equal("4/5 Flying", Is(game, it));
        var (first, second) = (Top(game, "Divination"), default(ObjectId));
        Pool(game, mana);
        Draws(game, 1);
        Assert.Equal((hand, Zone.Hand, hand == 3 ? 0 : 1), (Hand(game), In(game, first), game.P0().Pool.Total));
        second = Top(game, "Divination");
        Pool(game, mana);
        Draws(game, 1);
        Assert.Equal((hand + 1, Zone.Hand), (Hand(game), In(game, second)));
        Turn(game, P1);
        Top(game, Body("Ox"));
        Pool(game, "{4}{U}");
        Draws(game, 1);
        Assert.Equal((hand + 2, 5), (Hand(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(Zone.Graveyard, true, Zone.Library)]
    [InlineData(Zone.Exile, true, Zone.Library)]
    [InlineData(Zone.Graveyard, false, Zone.Graveyard)]
    [InlineData(Zone.Hand, true, Zone.Hand)]
    public void God_Eternal_Kefnet_goes_third_from_the_top(Zone to, bool yes, Zone ends)
    {
        var game = Start(new Do(yes: yes));
        var it = Enter(game, "God-Eternal Kefnet");
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal(ends, In(game, it));
        if (ends == Zone.Library) Assert.Equal(it, game.P0().Library[2]);
    }

    [Theory]
    [InlineData("Trick", Zone.Graveyard)]
    [InlineData("Emrakul, the Aeons Torn", Zone.Battlefield)]
    public void Fear_of_Impostors_counters_a_spell_and_gives_its_controller_a_manifest(string spell, Zone zone)
    {
        var game = Start(new Do(spell), new Do("Ox"));
        var ox = Deck(game, "Plains Ox:3 Cow:1", P1)[1];
        Turn(game, P1);
        var it = spell == "Trick" ? As(game, Trick(), "{1}", by: P1, settle: false) : Cast(game, spell, P1, settle: false);
        var fear = As(game, "Fear of Impostors", "{1}{U}{U}");
        Assert.Equal((zone, "3/2"), (In(game, it), PT(game, fear)));
        var made = game.State.Object(ox);
        Assert.Equal((Zone.Battlefield, true, P1, "2/2"), (made.Zone, made.FaceDown, made.Controller, PT(game, ox)));
        Assert.Contains("Plains", GraveOf(game, P1));
        Assert.DoesNotContain(game.State.Battlefield, x => x.FaceDown && x.Controller == P0);
    }

    [Fact]
    public void Rendmaw_gives_everyone_a_goaded_Bird_as_it_enters_and_for_each_card_of_two_types_you_play()
    {
        var game = Start();
        var it = Play(game, "Rendmaw, Creaking Nest", "{3}{B}{G}");
        Assert.Equal("5/5 Menace,Reach", Is(game, it));
        void Birds(int count) => Assert.Equal((count, count), (On(game, "Bird"), On(game, "Bird", P1)));
        Birds(1);
        var (mine, theirs) = (Tokens(game)[0], Tokens(game, P1)[0]);
        Assert.Equal(("2/2 Black Creature Bird", "2/2 Flying", true, true), (Looks(game, theirs.Id), Is(game, theirs.Id), theirs.Tapped, mine.Tapped));
        As(game, Golem(), "{2}");
        Birds(2);
        PlayLand(game, "Seat of the Synod");
        Birds(3);
        As(game, Body("Ox"), "{1}{G}");
        As(game, Hero("Legend"), "{1}{W}");
        Birds(3);
        Turn(game, P1);
        As(game, Golem(), "{2}", by: P1);
        Birds(3);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal((true, true), (Goaded(game, mine.Id), Goaded(game, theirs.Id)));
            Turn(game, i % 2 == 0 ? P0 : P1);
        }
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(game.State.ActivePlayer, P0);
        Assert.Equal("Bird,Bird,Bird", Attackers(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sauron_the_Necromancer_raises_a_Wraith_that_stays_only_while_he_bears_the_Ring(bool bearer)
    {
        var game = Start(new Do("Sauron, the Necromancer|Serra Angel"));
        var it = Play(game, "Sauron, the Necromancer", "{3}{B}{B}");
        Assert.Equal("4/4 Menace", Is(game, it));
        if (bearer) As(game, "Birthday Escape", "{U}");
        var angel = Grave(game, "Serra Angel");
        Declare(game, it);
        var token = Tokens(game).Single();
        Assert.Equal((Zone.Exile, "Serra Angel", "3/3 Black Creature Wraith", "3/3 Flying,Menace,Vigilance", true, true), (In(game, angel), token.Card.Name, Looks(game, token.Id), Is(game, token.Id), token.Tapped, token.Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal(13, Life(game, P1));
        Go(game, Step.End);
        Assert.Equal(bearer ? 1 : 0, Tokens(game).Count);
    }

    [Fact]
    public void Echoing_Assault_doubles_an_attacker_as_a_1_1_with_menace_until_the_end_step()
    {
        var game = Start(new Do("Ace|Tok|Home"));
        var it = Play(game, "Echoing Assault", "{4}{R}");
        var (ace, token, home, theirs) = (Mine(game, 5, 5, "Ace", keywords: "Flying"), Token(game), Mine(game, name: "Home"), Token(game, P1));
        Assert.Equal((true, false, false), (Has(game, token, "Menace"), Has(game, ace, "Menace"), Has(game, theirs, "Menace")));
        Declare(game, ace, token);
        if (Offer(game) is { } offered) Assert.Equal("Ace", offered);
        var copy = Tokens(game).Single(x => x.Card.Name == "Ace");
        Assert.Equal(("1/1 Flying,Menace", true, true), (Is(game, copy.Id), copy.Tapped, copy.Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal(13, Life(game, P1));
        Go(game, Step.End);
        Assert.Equal((1, Zone.Battlefield), (Tokens(game).Count, In(game, ace)));
    }

    [Theory]
    [InlineData("Ezio|Ox", "Cow,Ezio", 2)]
    [InlineData("none", "Cow", 1)]
    public void Altair_remembers_an_Assassin_and_has_every_creature_remembered_attack_with_him(string pick, string names, int count)
    {
        var game = Start();
        var it = Play(game, "Altaïr Ibn-La'Ahad", "{R}{W}{B}");
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        var (ezio, ox) = (Grave(game, Body("Ezio", 2, 2, "Assassin")), Grave(game, Body("Ox")));
        Count(game, Exiled(game, Body("Cow", 4, 4)), "memory", 1);
        Count(game, Exiled(game, Body("Theirs"), P1), "memory", 1);
        Exiled(game, Body("Forgotten"));
        Count(game, Exiled(game, Trick()), "memory", 1);
        Say(game, "target", pick);
        Declare(game, it);
        Assert.Equal((names, Zone.Graveyard, "Ezio"), (string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()), In(game, ox), Offer(game, "target")));
        Assert.Equal((count, count), (Tokens(game).Count(x => x.Tapped), Tokens(game).Count(x => x.Attacking)));
        if (count == 2) Assert.Equal((Zone.Exile, 1), (In(game, ezio), Counters(game, ezio, "memory")));
        Blocks(game);
        Strike(game);
        Assert.Equal((count == 2 ? 11 : 13, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Mishra_Eminent_One_builds_a_Warform_of_an_artifact_for_a_turn()
    {
        var game = Start(new Do("Sol Ring"));
        var it = Play(game, "Mishra, Eminent One", "{2}{U}{B}{R}");
        Assert.Equal("5/4", PT(game, it));
        var (ring, stone, golem, theirs) = (Put(game, "Sol Ring"), Stone(game), Put(game, Golem(), P0), Stone(game, P1, "Theirs"));
        Go(game, Step.BeginCombat);
        Assert.Equal("Sol Ring,Stone", Offer(game));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Mishra's Warform", "4/4 Colorless Artifact Creature Construct", true, "C"), (game.State.Object(token).Card.Name, Looks(game, token), Has(game, token, "Haste"), TapsFor(game, token)[..1]));
        Combat(game, Step.DeclareAttackers, [token]);
        Assert.Equal("Mishra's Warform", Attackers(game));
        Blocks(game);
        Strike(game);
        Assert.Equal(16, Life(game, P1));
        Go(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, ring)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Dain_Ironfoot_brings_an_Axe_and_makes_every_equipped_attacker_strike_twice()
    {
        var game = Start(new Do("Mine"));
        var (mine, bare, foe) = (Mine(game), Mine(game, name: "Bare"), Foe(game));
        var it = Play(game, "Dáin Ironfoot", "{2}{R}");
        var axe = Tokens(game).Single().Id;
        Assert.Equal(("Axe", "Colorless Artifact Equipment", mine, "3/2 2/2 1/4 2/2"), (game.State.Object(axe).Card.Name, Looks(game, axe), On(game, axe), PTs(game, mine, bare, it, foe)));
        Declare(game, mine, bare);
        Assert.Equal("", Kw(game, mine));
        game.Emit(new CombatEnded());
        foreach (var id in new[] { mine, bare }) game.Emit(new Untapped(id));
        Declare(game, it, mine, bare);
        Assert.Equal("1/4; 3/2 DoubleStrike; 2/2", Is(game, it, mine, bare));
        Strike(game);
        Go(game, Step.Main2);
        Say(game, "equip", "Bare");
        Say(game, "target", "Bare");
        Pay(game, axe, "{2}", "equip");
        Assert.Equal(bare, On(game, axe));
        Turn(game, P1);
        Assert.Equal("", Kw(game, mine));
    }

    [Fact]
    public void Liberated_Livestock_frees_three_animals_each_with_an_Aura_from_hand_or_graveyard()
    {
        var game = Start(new Do("Holy Strength|Pacifism|Wild Growth"));
        var it = Play(game, "Liberated Livestock", "{5}{W}");
        Assert.Equal("4/6", PT(game, it));
        var (pacifism, strength, growth, theirs) = (Held(game, "Pacifism"), Grave(game, "Holy Strength"), Held(game, "Wild Growth"), Grave(game, "Holy Strength", P1));
        Dies(game, it);
        var tokens = Tokens(game);
        Assert.Equal("Bird,Cat,Ox", string.Join(",", tokens.Select(x => x.Card.Name).Order()));
        Assert.Equal((true, true), (Has(game, tokens.Single(x => x.Card.Name == "Cat").Id, "Lifelink"), Has(game, tokens.Single(x => x.Card.Name == "Bird").Id, "Flying")));
        var hosts = new[] { On(game, pacifism), On(game, strength) };
        Assert.All(hosts, x => Assert.Contains(tokens, t => t.Id == x));
        Assert.NotEqual(hosts[0], hosts[1]);
        Assert.Equal("Hand,Graveyard", Zones(game, growth, theirs));
        foreach (var x in tokens)
            Assert.Equal((x.Card.Name == "Ox" ? 2 : 1) + (x.Id == hosts[1] ? 1 : 0), Now(game, x.Id).Power);
    }

    [Fact]
    public void Liberated_Livestock_needs_no_Aura()
    {
        var game = Start(new Do(yes: false));
        Held(game, "Pacifism");
        Dies(game, Put(game, "Liberated Livestock"));
        Assert.Equal(("1/1 White Creature Bird, 1/1 White Creature Cat, 2/4 White Creature Ox", 1), (Made(game), Hand(game)));
    }

    [Fact]
    public void Sword_of_Wealth_and_Power_pays_with_a_Treasure_and_a_copy_of_the_next_spell()
    {
        var game = Start(new Do("Mine|P1"), new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Sword of Wealth and Power", "{3}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal((mine, "4/4"), (On(game, it), PT(game, mine)));
        As(game, "Shock", "{R}", settle: false);
        Assert.DoesNotContain(TargetRef.Of(mine), game.State.Stack[0].Targets);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
        Raid(game, mine);
        Assert.Equal((14, 1), (Life(game, P1), On(game, "Treasure")));
        Go(game, Step.Main2);
        As(game, Body("Ox"), "{1}{G}");
        As(game, "Lava Spike", "{R}");
        Assert.Equal(8, Life(game, P1));
        As(game, "Lava Spike", "{R}");
        Assert.Equal(5, Life(game, P1));
    }

    [Theory]
    [InlineData(3, 0, 0)]
    [InlineData(4, 1, 0)]
    [InlineData(5, 1, 0)]
    [InlineData(6, 1, 1)]
    public void Mr_House_pays_a_Robot_for_a_high_roll_and_a_Treasure_for_the_highest(int roll, int robots, int treasures)
    {
        var game = Start();
        var it = Play(game, "Mr. House, President and CEO", "{R}{W}{B}");
        Assert.Equal("0/4", PT(game, it));
        Load(game, 6, roll);
        Pay(game, it, "{4}{T}", "roll");
        Assert.Equal((robots, treasures), (On(game, "Robot"), On(game, "Treasure")));
        if (robots == 1) Assert.Equal("3/3 Colorless Artifact Creature Robot", Looks(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Mr_House_rolls_a_die_more_for_each_Treasure_spent()
    {
        var game = Start();
        As(game, "Strike It Rich", "{R}"); As(game, "Strike It Rich", "{R}");
        Lands(game, 2);
        var it = Put(game, "Mr. House, President and CEO");
        Load(game, 6, 6, 4, 6);
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((3, 2), (On(game, "Robot"), On(game, "Treasure")));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 1)]
    public void Polukranos_fights_any_number_of_their_creatures_when_it_becomes_monstrous(int foes, int least)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Polukranos, World Eater", "{2}{G}{G}");
        Assert.Equal("5/5", PT(game, it));
        var mine = Mine(game);
        var ids = Enumerable.Range(0, foes).Select(_ => Foe(game, 2, 9)).ToArray();
        Pool(game, "{6}{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("8/8", 3, 2 * foes, 0), (PT(game, it), ids.Sum(x => Damage(game, x)), Damage(game, it), Damage(game, mine)));
        Assert.All(ids, x => Assert.True(Damage(game, x) >= least));
        Pool(game, "{6}{G}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("8/8", 3), (PT(game, it), ids.Sum(x => Damage(game, x))));
    }

    [Theory]
    [InlineData(0, 19)]
    [InlineData(2, 17)]
    public void Mjolnir_Storm_Hammer_stuns_a_defender_and_strikes_for_their_tapped_creatures(int tapped, int life)
    {
        var game = Start(new Do("Thor|Foe"));
        var (plain, thor) = (Mine(game), Put(game, Hero("Thor", 1, 1), P0));
        var it = Play(game, "Mjölnir, Storm Hammer", "{4}");
        Assert.Equal(thor, On(game, it));
        var foe = Foe(game);
        for (var i = 0; i < tapped; i++) game.Emit(new Tapped(Foe(game, name: "Spent")));
        game.Emit(new Tapped(Stone(game, P1)));
        Declare(game, thor);
        Assert.Equal((true, 1, life), (Tapped(game, foe), Counters(game, foe, "stun"), Life(game, P1)));
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Say(game, "equip", "Mine");
        Say(game, "target", "Mine");
        Pay(game, it, "{4}", "equip");
        Assert.Equal(plain, On(game, it));
    }

    [Fact]
    public void Sword_of_War_and_Peace_burns_for_their_hand_and_heals_for_yours()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Sword of War and Peace", "{3}");
        Pay(game, it, "{2}", "equip");
        var (red, green) = (Foe(game, cost: "{1}{R}"), Foe(game));
        for (var i = 0; i < 3; i++) Held(game, "Plains", P1);
        Held(game, "Forest"); Held(game, "Forest");
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (red, mine)));
        Strike(game);
        Assert.Equal(("4/4", "22:13"), (PT(game, mine), Lives(game)));
        As(game, "Shock", "{R}", settle: false);
        Assert.DoesNotContain(TargetRef.Of(mine), game.State.Stack[0].Targets);
    }

    [Fact]
    public void Brallin_grows_and_burns_for_each_card_you_discard_and_leads_sharks()
    {
        var game = Start(new Do("P0|Jaws"));
        var shabraz = Shelve(game, "Shabraz, the Skyshark");
        var it = Play(game, "Brallin, Skyshark Rider", "{3}{R}");
        Assert.Equal((Zone.Hand, true, "3/3"), (In(game, shabraz), Shuffled(game), PT(game, it)));
        game.Discard(P0, Held(game, "Forest"));
        game.Discard(P0, Held(game, "Forest"));
        game.Discard(P1, Held(game, "Plains", P1));
        Settle(game);
        Assert.Equal(("5/5", "20:18"), (PT(game, it), Lives(game)));
        var jaws = Mine(game, name: "Jaws", type: "Shark");
        Say(game, "target", "Brallin, Skyshark Rider|Jaws");
        Pay(game, it, "{R}", "trample");
        Assert.Equal((true, false), (Has(game, jaws, "Trample"), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.False(Has(game, jaws, "Trample"));
    }

    [Fact]
    public void Golden_Argosy_takes_its_crew_away_until_the_end_step()
    {
        var game = Start();
        var copter = Put(game, "Smuggler's Copter");
        var (jason, orpheus, other, home) = (Mine(game, 1, 1, "Jason"), Mine(game, 1, 1, "Orpheus"), Mine(game, 1, 1, "Other"), Mine(game, 1, 1, "Home"));
        Give(game, orpheus, P0);
        var it = Play(game, "Golden Argosy", "{4}");
        Say(game, "crew", "Other");
        Pay(game, copter, "", "crew");
        Say(game, "crew", "Jason|Orpheus");
        Pay(game, it, "", "crew");
        Assert.Equal(("TTTU", "3/6"), (Turned(game, jason, orpheus, other, home), PT(game, it)));
        Count(game, jason, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal("Exile,Exile,Battlefield,Battlefield", Zones(game, jason, orpheus, other, home));
        Blocks(game);
        Strike(game);
        Dies(game, it);
        Go(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield", "TT", 0), (Zones(game, jason, orpheus), Turned(game, jason, orpheus), Counters(game, jason)));
    }

    [Fact]
    public void Astral_Drift_sends_a_creature_away_until_the_end_step_when_you_cycle_another_card()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Give(game, foe, P0);
        Play(game, "Astral Drift", "{2}{W}");
        Turn(game, P1);
        var theirs = Held(game, "Barkhide Mauler", P1);
        Pool(game, "{2}", P1);
        game.Take(Abilities(game, theirs, P1).Single(), P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Pay(game, Held(game, "Barkhide Mauler"), "{2}", "cycling");
        Assert.Equal((Zone.Exile, Zone.Battlefield, 1), (In(game, foe), In(game, mine), Hand(game)));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Theory]
    [InlineData(false, true, 1, 1)]
    [InlineData(true, true, 2, 1)]
    [InlineData(false, false, 0, 1)]
    public void Astral_Drift_cycled_itself_does_the_same(bool another, bool yes, int gone, int drawn)
    {
        var game = Start(new Do("Foe", yes: yes));
        Of(game).Fresh = true;
        ObjectId[] foes = [Foe(game), Foe(game), Foe(game)];
        if (another) Put(game, "Astral Drift");
        else Grave(game, "Astral Drift");
        Say(game, "target", "Foe");
        if (!yes) Say(game, "exile target", "no");
        Pay(game, Held(game, "Astral Drift"), "{2}{W}", "cycling");
        Assert.Equal((gone, drawn), (foes.Count(x => In(game, x) == Zone.Exile), Hand(game)));
        Go(game, Step.End);
        Assert.Equal(3, On(game, "Foe", P1));
    }

    [Fact]
    public void Power_Pack_keeps_a_spell_of_your_graveyard_for_your_next_upkeep()
    {
        var game = Start(new Do("P1"));
        var it = Way(game, "Power Pack", "{1}{R}{G}{W}{U}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("4/4 Flying,Haste,Trample,Vigilance", Is(game, it));
        var (ox, spike, theirs) = (Grave(game, Body("Ox")), Grave(game, "Lava Spike"), Grave(game, "Shock", P1));
        Raid(game, it);
        Assert.Equal("Graveyard,Exile,Graveyard", Zones(game, ox, spike, theirs));
        Go(game, Step.Main2);
        Assert.False(Playable(game, spike, "{R}"));
        var shock = As(game, "Shock", "{R}");
        Assert.Equal((Zone.Graveyard, 14), (In(game, shock), Life(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(14, Life(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((11, Zone.Exile), (Life(game, P1), In(game, spike)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Power_Pack_may_leave_the_spell_in_exile_and_takes_one_of_two()
    {
        var game = Start(new Do("P1", yes: false));
        var it = Put(game, "Power Pack");
        Grave(game, "Lava Spike"); Grave(game, "Lava Spike");
        Raid(game, it);
        Assert.Equal(("Lava Spike", "Lava Spike"), (ExileOf(game), GraveOf(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Lava Spike", 16), (ExileOf(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Knight", "Rune", "Ox")]
    [InlineData("Bear", "", "Rune")]
    public void Sidar_Jabari_loots_when_Knights_attack(string type, string hand, string grave)
    {
        var game = Start(new Do("Ox"));
        Deck(game, "Ox:3 Cow:1");
        Put(game, "Sidar Jabari of Zhalfir");
        var (mine, other) = (Mine(game, type: type), Mine(game, type: type));
        if (type == "Bear") { Grave(game, Trick(name: "Rune")); }
        else Held(game, Trick(name: "Rune"));
        Say(game, "discard", "Ox");
        Declare(game, mine, other);
        Assert.Equal((hand, grave, type == "Knight" ? "Cow" : "Ox"), (HandOf(game), GraveOf(game), Tops(game, 1)));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        var before = Library(game);
        Declare(game, Foe(game, type: "Knight"));
        Assert.Equal(before, Library(game));
    }

    [Fact]
    public void Sidar_Jabari_brings_a_Knight_back_with_his_damage()
    {
        var game = Start(new Do("Ox|Sir"));
        var it = Play(game, "Sidar Jabari of Zhalfir", "{1}{W}{U}{B}");
        Assert.Equal("4/3 FirstStrike,Flying", Is(game, it));
        var (ox, sir) = (Grave(game, Body("Ox")), Grave(game, Body("Sir", type: "Human Knight")));
        Raid(game, it);
        Assert.Equal("Graveyard,Battlefield", Zones(game, ox, sir));
    }

    [Fact]
    public void Coveted_Falcon_gives_permanents_away_for_cards_and_fetches_one_back_when_it_attacks()
    {
        var game = Start(new Do("P1|Stone|Charm|Foe"));
        var it = Way(game, "Coveted Falcon", "{3}", "face down");
        var (stone, charm, mine, foe) = (Stone(game), Charm(game), Mine(game), Foe(game));
        Unmask(game, it, "{1}{U}");
        Assert.Equal(("1/4 Flying", "Charm,Foe,Stone", 2), (Is(game, it), Board(game, P1), Hand(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Say(game, "target", "Foe|Stone|Mine");
        Declare(game, it);
        Assert.Equal(("Charm,Stone", P0, P1, P1), (Offer(game, "target"), game.State.Object(stone).Controller, game.State.Object(charm).Controller, game.State.Object(foe).Controller));
        Turn(game, P1);
        Assert.Equal((P0, P0), (game.State.Object(stone).Controller, game.State.Object(mine).Controller));
    }

    [Fact]
    public void Coveted_Falcon_may_give_nothing_and_casts_for_its_cost()
    {
        var game = Start();
        Play(game, "Coveted Falcon", "{1}{U}{U}");
        var it = Way(game, "Coveted Falcon", "{3}", "face down");
        Say(game, "target", "P1");
        Unmask(game, it, "{1}{U}");
        Assert.Equal((0, "", P0), (Hand(game), Board(game, P1), game.State.Object(it).Controller));
    }

    [Fact]
    public void Ethereal_Valkyrie_foretells_a_card_of_your_hand_for_two_less()
    {
        var game = Start(new Do("Ox"));
        Deck(game, "Island Plains");
        var ox = Held(game, Body("Ox", cost: "{3}{G}"));
        var it = Play(game, "Ethereal Valkyrie", "{4}{W}{U}");
        Assert.Equal(("4/4 Flying", "Exile down ", "Island"), (Is(game, it), Veiled(game, ox), HandOf(game)));
        Assert.False(For(game, ox, "{7}{G}"));
        Say(game, "", "Island");
        Declare(game, it);
        Assert.Equal(("Plains", "Island,Ox"), (HandOf(game), ExileOf(game)));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false, true), (For(game, ox, "{G}"), For(game, ox, "{2}"), For(game, ox, "{1}{G}")));
        As(game, ox, "{1}{G}");
        Assert.Equal((Zone.Battlefield, false), (In(game, ox), game.State.Object(ox).FaceDown));
        Assert.False(Playable(game, game.P0().Exile[0]));
    }

    [Theory]
    [InlineData("PP", 1, 17)]
    [InlineData("PJ", 1, 17)]
    [InlineData("P", 0, 20)]
    [InlineData("J", 0, 20)]
    public void Tomik_punishes_an_attack_by_two_on_you_and_your_planeswalkers(string at, int cards, int life)
    {
        var game = Start();
        var jace = Put(game, "Jace Beleren");
        Put(game, "Jace Beleren", P1);
        var it = Play(game, "Tomik, Wielder of Law", "{W}{B}");
        Assert.Equal("2/4 Flying,Vigilance", Is(game, it));
        Turn(game, P1);
        var foes = at.Select(_ => Foe(game)).ToArray();
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [.. foes], foes.Zip(at).ToImmutableDictionary(x => x.First, x => x.Second == 'J' ? TargetRef.Of(jace) : TargetRef.Of(P0))));
        Settle(game);
        Assert.Equal((cards, $"20:{life}"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Tomik_minds_nobodys_attack_but_an_opponents()
    {
        var game = Start();
        Put(game, "Tomik, Wielder of Law");
        Declare(game, Mine(game), Mine(game));
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Heroic_Sacrifice_has_one_creature_take_all_the_damage_and_leave_its_counters()
    {
        var game = Start(new Do("Hero|Mine"));
        var (hero, mine, foe) = (Mine(game, 1, 6, "Hero"), Mine(game), Foe(game, 3, 9));
        Count(game, hero, "+1/+1", 2);
        Count(game, hero, "shield", 0);
        Way(game, "Heroic Sacrifice", "{1}{W}", null);
        Hit(game, foe, P0, 3, false);
        Hit(game, foe, mine, 3);
        Hit(game, hero, foe, 1);
        Hit(game, foe, P1, 1, false);
        Assert.Equal(("20:19", 6, 0, 1), (Lives(game), Damage(game, hero), Damage(game, mine), Damage(game, foe)));
        Say(game, "target", "Mine");
        Hit(game, foe, P0, 3, false);
        Assert.Equal((Zone.Graveyard, 2, "4/4", 1, 20), (In(game, hero), Counters(game, mine), PT(game, mine), Hand(game), Life(game)));
        Hit(game, foe, P0, 3, false);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Heroic_Sacrifice_ends_with_the_turn()
    {
        var game = Start(new Do("Hero"));
        var (hero, foe) = (Mine(game, 1, 6, "Hero"), Foe(game));
        As(game, "Heroic Sacrifice", "{1}{W}");
        Turn(game, P1);
        Raid(game, foe);
        Assert.Equal((18, 0), (Life(game), Damage(game, hero)));
        Dies(game, hero);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData("Ox:5")]
    [InlineData("Island")]
    public void Lobelia_steals_a_look_and_a_card_to_play_for_nothing_this_turn(string card)
    {
        var game = Start(new Do("Stone", says: "play"));
        var top = Deck(game, card, P1)[0];
        var it = Play(game, "Lobelia, Defender of Bag End", "{2}{B}");
        Assert.Equal(("2/2", "Exile down 0"), (PT(game, it), Veiled(game, top)));
        Assert.False(Playable(game, top));
        Assert.Empty(Abilities(game, it));
        var stone = Stone(game);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, true), (In(game, stone), Playable(game, top)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, top));
        Stone(game);
        Pay(game, it, "{T}");
        if (card == "Island") Land(game, top);
        else As(game, top, "");
        Assert.Equal((Zone.Battlefield, P0, "20:20"), (In(game, top), game.State.Object(top).Controller, Lives(game)));
    }

    [Fact]
    public void Lobelia_drains_two()
    {
        var game = Start(new Do("Stone", says: "loses 2 life"));
        var it = Enter(game, "Lobelia, Defender of Bag End");
        Stone(game);
        Pay(game, it, "{T}");
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Breeches_plunders_once_for_all_the_Pirates_that_hit_together()
    {
        var game = Start();
        var it = Play(game, "Breeches, Brazen Plunderer", "{3}{R}");
        Assert.Equal("3/3 Menace", Is(game, it));
        var (pirate, bear) = (Mine(game, type: "Pirate"), Mine(game));
        var ox = Top(game, Body("Ox", cost: "{1}{W}"), P1);
        var island = Deck(game, "Island", P1)[0];
        Raid(game, bear);
        Assert.Equal("", ExileOf(game, P1));
        Raid(game, it, pirate);
        Assert.Equal("Island", ExileOf(game, P1));
        Go(game, Step.Main2);
        Land(game, island);
        game.Emit(new Tapped(island));
        Hit(game, pirate, P1, 1, false);
        Assert.Equal((Zone.Battlefield, Zone.Exile, true, false), (In(game, island), In(game, ox), For(game, ox, "{R}{R}"), For(game, ox, "{R}")));
        Hit(game, pirate, P0, 1, false);
        Assert.Equal("", ExileOf(game));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, ox, "{R}{R}"));
    }

    [Fact]
    public void Chiss_Goria_lets_you_cast_one_artifact_of_five_cards_with_affinity()
    {
        var game = Start();
        Stone(game); Stone(game); Stone(game, P1);
        var it = Play(game, "Chiss-Goria, Forge Tyrant", "{4}{R}{R}{R}");
        Assert.Equal("5/4 Flying,Haste", Is(game, it));
        var cards = Deck(game, "Rune:6:Artifact Idol:5:Artifact Ox:1 Island Cow:1 Yak:1");
        Declare(game, it);
        Assert.Equal(("Cow,Idol,Island,Ox,Rune", "Yak"), (ExileOf(game), Tops(game, 1)));
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal((false, false, false, true), (Playable(game, cards[2], "{1}"), Playable(game, cards[3]), For(game, cards[0], "{3}"), For(game, cards[1], "{3}")));
        Assert.False(For(game, Held(game, Thing("Held", "{3}", "Artifact")), "{1}"));
        As(game, cards[0], "{4}");
        Assert.False(For(game, cards[1], "{5}"));
    }

    [Fact]
    public void Chiss_Goria_gives_the_artifact_for_the_turn_alone()
    {
        var game = Start();
        var it = Put(game, "Chiss-Goria, Forge Tyrant");
        var rune = Deck(game, "Rune:2:Artifact")[0];
        Raid(game, it);
        Go(game, Step.Main2);
        Assert.True(For(game, rune, "{2}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, rune, "{2}"));
    }

    [Fact]
    public void Extraordinary_Journey_exiles_creatures_their_owners_may_play_and_draws_as_they_come_back()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, two, foe, other) = (Mine(game), Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = As(game, "Extraordinary Journey", "{6}{U}{U}");
        Assert.Equal(("Exile,Exile,Exile,Battlefield", 0), (Zones(game, mine, two, foe, other), Hand(game)));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal(0, Hand(game));
        Assert.Equal((true, false, false, false), (For(game, mine, "{1}{G}"), For(game, mine, "{G}"), For(game, mine, "{1}{G}", by: P1), For(game, foe, "{1}{G}")));
        As(game, mine, "{1}{G}");
        Assert.Equal(1, Hand(game));
        As(game, two, "{1}{G}");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        As(game, foe, "{1}{G}", by: P1);
        Assert.Equal((2, 0, P1), (Hand(game), Hand(game, P1), game.State.Object(foe).Controller));
        Turn(game, P0);
        Dies(game, it);
        game.MoveToZone(Exiled(game, Body("Yak")), Zone.Battlefield);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Extraordinary_Journey_draws_for_a_creature_put_down_from_exile_and_keeps_its_leave_when_it_is_gone()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = As(game, "Extraordinary Journey", "{2}{U}{U}");
        game.MoveToZone(Exiled(game, Body("Yak")), Zone.Battlefield);
        Settle(game);
        Assert.Equal(1, Hand(game));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, mine, "{1}{G}"));
    }

    [Theory]
    [InlineData(true, 0, "2/2 White Creature Ally")]
    [InlineData(true, 2, "4/4 White Creature Ally")]
    [InlineData(false, 2, "")]
    public void Iroh_gives_a_permanent_away_for_an_Ally_as_large_as_his_gifts(bool yes, int before, string made)
    {
        var game = Start(new Do("P1|Stone", yes: yes));
        var it = Play(game, "Iroh, Tea Master", "{1}{R}{W}");
        Assert.Equal(("2/2", 1), (PT(game, it), On(game, "Food")));
        for (var i = 0; i < before; i++) Give(game, Mine(game), P1);
        Foe(game);
        var stone = Stone(game);
        Go(game, Step.BeginCombat);
        Assert.Equal((yes ? P1 : P0, made), (game.State.Object(stone).Controller, string.Join(", ", Tokens(game).Where(x => x.Card.Name != "Food").Select(x => Looks(game, x.Id)))));
        Turn(game, P1);
        Assert.Equal(yes ? P1 : P0, game.State.Object(stone).Controller);
    }

    [Fact]
    public void The_Weaver_King_takes_a_creature_milled_this_turn()
    {
        var game = Start(new Do("Old|Cow"));
        var it = Play(game, "The Weaver King", "{4}{U}{B}");
        Assert.Equal("3/6 Shadow", Is(game, it));
        var old = Grave(game, Body("Old"), P1);
        var (foe, _) = (Foe(game), Grave(game, Body("Own")));
        var cards = Deck(game, "Ox:3 Island Cow:2 Yak:1", P1);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal(("Cow,Ox", "Island,Old,Ox", "Yak", P0), (Offer(game), GraveOf(game, P1), Tops(game, 1, P1), game.State.Object(cards[2]).Controller));
        Assert.Equal((Zone.Battlefield, 17), (In(game, cards[2]), Life(game, P1)));
    }

    [Fact]
    public void Thieving_Amalgam_manifests_their_top_card_in_their_upkeep_and_drains_when_it_dies()
    {
        var game = Start();
        var it = Play(game, "Thieving Amalgam", "{5}{B}{B}");
        Assert.Equal("6/7", PT(game, it));
        var ox = Top(game, Body("Ox", 3, 3), P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Empty(Manifested(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("2/2", true, P0), (PT(game, ox), game.State.Object(ox).FaceDown, game.State.Object(ox).Controller));
        Turn(game, P0);
        Unmask(game, ox, "{1}{G}");
        Assert.Equal("3/3", PT(game, ox));
        Dies(game, ox);
        Assert.Equal(("22:18", "Ox"), (Lives(game), GraveOf(game, P1)));
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Assert.Equal("22:18", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Dies(game, Manifested(game).Single().Id);
        Assert.Equal("24:16", Lives(game));
    }

    [Fact]
    public void Kaima_goads_what_your_Auras_enchant_and_grows_with_each()
    {
        var game = Start();
        var it = Play(game, "Kaima, the Fractured Calm", "{2}{R}{G}");
        Assert.Equal("3/3", PT(game, it));
        var (one, two, own, bare, mine) = (Foe(game), Foe(game), Foe(game), Foe(game), Mine(game));
        Wear(game, "Holy Strength", one); Wear(game, "Holy Strength", one); Wear(game, "Holy Strength", two); Wear(game, "Holy Strength", mine);
        Wear(game, "Holy Strength", own, P1);
        Go(game, Step.End);
        Assert.Equal((2, true, true, false, false, false), (Counters(game, it), Goaded(game, one), Goaded(game, two), Goaded(game, own), Goaded(game, bare), Goaded(game, mine)));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((true, true, false), (game.State.Object(one).Attacking, game.State.Object(two).Attacking, game.State.Object(bare).Attacking));
        Go(game, Step.End);
        Assert.Equal(2, Counters(game, it));
        Turn(game, P0);
        Assert.False(Goaded(game, one));
    }

    [Theory]
    [InlineData("Mine|Three", 5, 17, 2)]
    [InlineData("Three", 3, 17, 0)]
    [InlineData("none", 0, 20, 0)]
    public void Kylox_sacrifices_for_cards_and_casts_their_spells_for_nothing(string fodder, int exiled, int life, int drawn)
    {
        var game = Start(new Do("Divination|Lava Spike|P1"));
        var it = Play(game, "Kylox, Visionary Inventor", "{5}{U}{R}");
        Assert.Equal("4/4 Haste,Menace", Is(game, it));
        var (mine, three) = (Mine(game), Mine(game, 3, 3, "Three"));
        Deck(game, "Forest Ox:1");
        Top(game, "Divination");
        Deck(game, "Forest Ox:1");
        Top(game, "Lava Spike");
        var library = Library(game);
        Say(game, "sacrifice", fodder);
        Declare(game, it);
        Assert.Equal((library - exiled - drawn, life, drawn), (Library(game), Life(game, P1), Hand(game)));
        Assert.Equal((fodder.Contains("Mine") ? Zone.Graveyard : Zone.Battlefield, fodder.Contains("Three") ? Zone.Graveyard : Zone.Battlefield), (In(game, mine), In(game, three)));
        Assert.Equal(exiled switch { 5 => "Forest,Forest,Ox", 3 => "Forest,Ox", _ => "" }, ExileOf(game));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("{2}", 2)]
    public void Kylox_has_ward_2(string mana, int damage)
    {
        var game = Start(second: new Do("Kylox, Visionary Inventor"));
        var it = Put(game, "Kylox, Visionary Inventor");
        var shock = Held(game, "Shock", P1);
        As(game, shock, "{R}", by: P1, settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((damage, 0), (Damage(game, it), game.State.Player(P1).Pool.Total));
    }

    [Fact]
    public void Witch_king_exiles_as_many_cards_as_the_power_of_your_attacking_Wraiths()
    {
        var game = Start();
        var it = Play(game, "Witch-king, Sky Scourge", "{5}{B}{R}");
        Assert.Equal("5/5 Flying,Undying", Is(game, it));
        var (wraith, home, bear) = (Mine(game, 1, 1, "Shade", "Wraith"), Mine(game, 7, 7, "Home", "Wraith"), Mine(game));
        var cards = Deck(game, "Ox:2 Island Ox:2 Ox:2 Ox:2 Cow:3 Yak:1");
        Declare(game, bear);
        Assert.Equal("", ExileOf(game));
        game.Emit(new CombatEnded());
        Declare(game, it, wraith);
        Assert.Equal(("Cow,Island,Ox,Ox,Ox,Ox", "Yak"), (ExileOf(game), Tops(game, 1)));
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Land(game, cards[1]);
        game.Emit(new Tapped(cards[1]));
        Assert.Equal((false, true), (For(game, cards[5], "{2}"), For(game, cards[5], "{3}")));
        As(game, cards[0], "{2}");
        Assert.Equal(Zone.Battlefield, In(game, cards[0]));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, cards[5], "{3}"));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Counters(game, it)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(2, "{2}{W}", "Cow,Emu,Ox", "Cow,Ox")]
    [InlineData(1, "{3}{W}", "Emu", "Emu")]
    [InlineData(0, "{4}{W}", null, "")]
    public void Knight_Errant_of_Eos_finds_creatures_no_dearer_than_the_number_that_convoked_it(int helpers, string mana, string offered, string hand)
    {
        var game = Start(new Do("Yak|Ox|Cow|Emu|Rune"));
        for (var i = 0; i < helpers; i++) Mine(game);
        Deck(game, "Ox:2 Cow:2 Yak:3 Rune:1:Artifact Emu:1 Forest Gnu:1");
        var it = As(game, "Knight-Errant of Eos", mana);
        Assert.Equal(("4/4", new string('T', helpers)), (PT(game, it), Turned(game, [.. Copies(game, "Mine")])));
        Assert.Equal((hand, true), (HandOf(game), Shuffled(game)));
        if (offered is not null) Assert.Equal(offered, Offer(game));
    }

    [Theory]
    [InlineData("", "Forest,One", "One")]
    [InlineData("{1}{B}{B}", "Forest,One,Three", "Three")]
    public void Grim_Servant_finds_a_card_no_dearer_than_your_devotion_to_black(string charm, string offered, string hand)
    {
        var game = Start(new Do("Four|Three|One"));
        if (charm != "") Charm(game, cost: charm);
        Charm(game, P1, cost: "{B}{B}{B}");
        Only(game, "Four:4 One:1 Three:3 Forest");
        var it = Play(game, "Grim Servant", "{3}{B}");
        Assert.Equal(("3/2 Menace", offered, hand, "17:20", 3, true), (Is(game, it), Offer(game), HandOf(game), Lives(game), Library(game), Shuffled(game)));
    }

    [Fact]
    public void Rosheen_Roaring_Prophet_digs_for_X_and_pays_for_it()
    {
        var game = Start(new Do("Ox|Blaze|P1"));
        Grave(game, "Fireball");
        Top(game, "Blaze");
        Deck(game, "Ox:1 Forest Forest");
        Top(game, "Banefire");
        Top(game, "Blaze");
        Deck(game, "Cow:1");
        var it = Play(game, "Rosheen, Roaring Prophet", "{2}{R}{G}");
        Assert.Equal(("4/4", "Banefire,Blaze", "Blaze", 6, "Blaze"), (PT(game, it), Offer(game), HandOf(game), Buried(game), Tops(game, 1)));
        Held(game, "Blaze"); var ox = Held(game, Body("Ox", cost: "{2}"));
        Pool(game, "");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((0, 4, true), (game.P0().Pool.Total, game.P0().RestrictedList.Sum(x => x.Amount), game.P0().RestrictedList.All(x => x.Color is null)));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        var offers = game.LegalActions(P0).OfType<CastSpell>().ToList();
        Assert.DoesNotContain(offers, x => x.Card == ox);
        game.Take(offers.First(x => game.State.Object(x.Card).Card.Name == "Blaze"), P0);
        Settle(game);
        Assert.Equal(("20:16", 0), (Lives(game), game.P0().RestrictedList.Sum(x => x.Amount)));
    }

    [Fact]
    public void The_Ur_Sphinx_makes_Sphinxes_cheaper_and_casts_a_card_milled_from_each_library()
    {
        var game = Start(new Do("Ox|Yak"));
        var it = Play(game, "The Ur-Sphinx", "{6}{W}{U}{B}");
        Assert.Equal("10/10 Flying", Is(game, it));
        var (riddler, bear) = (Held(game, Body("Riddler", type: "Sphinx", cost: "{2}{U}")), Held(game, Body("Bear", cost: "{2}{U}")));
        Assert.Equal((false, true, false), (For(game, riddler, "{U}"), For(game, riddler, "{1}{U}"), For(game, bear, "{1}{U}")));
        As(game, riddler, "{1}{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        Grave(game, Body("Old"));
        var (own, theirs) = (Deck(game, "Ox:5 Forest Emu:1"), Deck(game, "Yak:7 Cow:1 Gnu:1", P1));
        Declare(game, it, riddler, Mine(game));
        Assert.Equal(("Battlefield,Graveyard,Library", "Battlefield,Graveyard,Library"), (Zones(game, own), Zones(game, theirs)));
        Assert.Equal((P0, P1), (game.State.Object(theirs[0]).Controller, game.State.Object(theirs[1]).Owner));
    }

    [Theory]
    [InlineData("{7}", true, true)]
    [InlineData("{7}", false, false)]
    [InlineData("{6}", true, false)]
    [InlineData("{6}{U}", true, false)]
    public void Ugins_Binding_clears_their_side_from_the_graveyard_for_a_great_colorless_spell(string cost, bool yes, bool clears)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, mine, stone, land) = (Foe(game), Mine(game), Stone(game, P1), Put(game, "Plains", P1));
        var it = Held(game, "Ugin's Binding");
        As(game, it, "{2}{U}", settle: false);
        Assert.Empty(Now(game, it).Colors);
        Settle(game);
        Assert.Equal("Hand,Graveyard", Zones(game, foe, it));
        foe = Foe(game);
        As(game, Golem(cost: cost), cost);
        Assert.Equal(clears ? "Hand,Battlefield,Hand,Battlefield,Exile" : "Battlefield,Battlefield,Battlefield,Battlefield,Graveyard", Zones(game, foe, mine, stone, land, it));
        Assert.Equal(1, On(game, "Golem"));
    }

    [Theory]
    [InlineData(2, "Ox")]
    [InlineData(3, "Cow")]
    [InlineData(1, "")]
    public void Isareth_wakes_a_creature_for_its_mana_value_and_it_does_not_die_again(int lands, string comes)
    {
        var game = Start(new Do("Ox|Cow"));
        var it = Play(game, "Isareth the Awakener", "{1}{B}{B}");
        Assert.Equal("3/3 Deathtouch", Is(game, it));
        Lands(game, lands, "Swamp");
        var (ox, cow) = (Grave(game, Body("Ox")), Grave(game, Body("Cow", cost: "{2}{G}")));
        Declare(game, it);
        Assert.Equal(comes, string.Join(",", new[] { ox, cow }.Where(x => In(game, x) == Zone.Battlefield).Select(x => game.State.Object(x).Card.Name)));
        if (comes == "") return;
        var woken = Id(game, comes);
        Assert.Equal((1, new string('T', lands)), (Counters(game, woken, "corpse"), Turned(game, [.. Copies(game, "Swamp")])));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Dies(game, woken);
        Assert.Equal(Zone.Exile, In(game, woken));
    }

    [Theory]
    [InlineData("Ox:4", true, 20, "16:16", true)]
    [InlineData("Ox:4", false, 20, "20:16", false)]
    [InlineData("Ox:4", true, 3, "3:16", false)]
    public void Bismuth_Mindrender_casts_their_next_card_for_life(string card, bool yes, int life, string lives, bool cast)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Bismuth Mindrender", "{3}{B}");
        Assert.Equal(("4/3 Menace", "4/3 Colorless Creature Eldrazi"), (Is(game, it), Looks(game, it)));
        game.ChangeLife(P0, life - 20, "test");
        Deck(game, $"Island {card} Cow:1", P1);
        Raid(game, it);
        Assert.Equal((lives, cast ? "Island" : "Island,Ox", cast ? 1 : 0, "Cow"), (Lives(game), ExileOf(game, P1), On(game, "Ox"), Tops(game, 1, P1)));
    }

    [Fact]
    public void The_Madcap_Jester_plays_their_top_card_until_the_end_of_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "The Madcap Jester", "{1}{U}{B}{R}");
        Assert.Equal("3/2", PT(game, it));
        var ox = Top(game, Body("Ox", cost: "{1}{W}{W}"), P1);
        var island = Deck(game, "Island", P1)[0];
        Raid(game, it);
        Assert.Equal(("Island", ""), (ExileOf(game, P1), ExileOf(game)));
        Go(game, Step.Main2);
        Land(game, island);
        Turn(game, P1);
        Dies(game, island);
        Turn(game, P0);
        Raid(game, it);
        Turn(game, P1);
        Assert.False(For(game, ox, "{R}{R}{R}", by: P1));
        Turn(game, P0);
        Dies(game, it);
        Assert.Equal((true, false), (For(game, ox, "{R}{R}{R}"), For(game, ox, "{R}{R}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, ox, "{R}{R}{R}"));
    }

    [Fact]
    public void The_Madcap_Jester_lengthens_the_leave_of_every_card_you_exile_from_their_library()
    {
        var game = Start();
        Put(game, "The Madcap Jester");
        Put(game, "The Ruinous Powers");
        var ox = Top(game, Body("Ox", cost: "{1}{W}{W}"), P1);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, ox, "{R}{R}{R}"));
    }

    [Theory]
    [InlineData(true, "Merlin", "Forest,Ox")]
    [InlineData(false, "", "")]
    public void Heirloom_Blade_finds_kin_of_the_dead_bearer(bool yes, string hand, string bottom)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game, type: "Cat Wizard");
        var it = Play(game, "Heirloom Blade", "{3}");
        Pay(game, it, "{1}", "equip");
        Assert.Equal("5/3", PT(game, mine));
        Top(game, Body("Merlin", type: "Human Wizard"));
        Deck(game, "Forest Ox:2");
        Dies(game, mine);
        Assert.Equal((hand, Zone.Battlefield), (HandOf(game), In(game, it)));
        if (yes) Assert.Equal(bottom, Bottoms(game, 2));
        else Assert.Equal("Forest,Ox,Merlin", Tops(game, 3));
    }

    [Fact]
    public void Spider_Man_Miles_Morales_strengthens_the_others_as_he_enters_and_attacks()
    {
        var game = Start();
        var (mine, two, foe) = (Mine(game), Mine(game), Foe(game));
        var it = Play(game, "Spider-Man, Miles Morales", "{4}{G}{G}");
        Assert.Equal("5/5 Trample,Vigilance; 3/3 Trample; 3/3 Trample; 2/2", Is(game, it, mine, two, foe));
        var late = Mine(game);
        Assert.Equal("2/2", Is(game, late));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(("5/5 Trample,Vigilance; 4/4 Trample; 4/4 Trample; 3/3 Trample; 2/2", false), (Is(game, it, mine, two, late, foe), Tapped(game, it)));
    }

    [Fact]
    public void Gimli_Mournful_Avenger_grows_hardens_and_fights_as_his_friends_fall()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 20);
        Dies(game, Mine(game));
        Dies(game, foe);
        foe = Foe(game, 1, 20);
        var it = Play(game, "Gimli, Mournful Avenger", "{1}{R}{G}");
        Assert.Equal("3/2", Is(game, it));
        Dies(game, Mine(game));
        Assert.Equal(("4/3 Indestructible", 0), (Is(game, it), Damage(game, foe)));
        Dies(game, Token(game));
        Assert.Equal(("5/4 Indestructible", 0), (Is(game, it), Damage(game, foe)));
        Dies(game, Mine(game));
        Assert.Equal(("6/5 Indestructible", 6, 1), (Is(game, it), Damage(game, foe), Damage(game, it)));
        Dies(game, Mine(game));
        Assert.Equal(("7/6 Indestructible", 6), (Is(game, it), Damage(game, foe)));
        Turn(game, P1);
        Assert.Equal("7/6", Is(game, it));
        Dies(game, Mine(game));
        Assert.Equal(("8/7", 0), (Is(game, it), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, true, 2, 2)]
    [InlineData(true, false, 2, 0)]
    [InlineData(false, true, 0, 2)]
    public void Agitator_Ant_feeds_a_creature_of_each_player_who_likes_and_goads_it(bool mine, bool theirs, int my, int their)
    {
        var game = Start(new Do("Mine", yes: mine), new Do("Foe", yes: theirs));
        var it = Play(game, "Agitator Ant", "{2}{R}");
        Assert.Equal("2/2", PT(game, it));
        var (own, foe, idle) = (Mine(game), Foe(game), Foe(game, name: "Idle"));
        Go(game, Step.End);
        Assert.Equal((my, their, 0), (Counters(game, own), Counters(game, foe), Counters(game, idle)));
        Assert.Equal((mine, theirs, false), (Goaded(game, own), Goaded(game, foe), Goaded(game, idle)));
    }

    [Theory]
    [InlineData("Ox:3", true, "Battlefield,Graveyard,Battlefield")]
    [InlineData("Ox:4", true, "Battlefield,Battlefield,Graveyard")]
    [InlineData("Island", true, "Battlefield,Battlefield,Battlefield")]
    [InlineData("Ox:4", false, "Graveyard,Battlefield,Battlefield")]
    [InlineData("", true, "Graveyard,Battlefield,Battlefield")]
    public void Argentum_Masticore_wants_a_card_each_upkeep_and_destroys_something_no_dearer(string held, bool yes, string zones)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Argentum Masticore", "{5}");
        Assert.Equal(("5/5 FirstStrike", true), (Is(game, it), Now(game, it).Keywords.Any(x => x.Contains("multicolored", StringComparison.OrdinalIgnoreCase))));
        var (foe, four, land, own) = (Foe(game, name: "Foe", cost: "{2}{G}"), Foe(game, name: "Four", cost: "{3}{G}"), Put(game, "Plains", P1), Stone(game));
        if (held == "Island") Held(game, "Island");
        else if (held != "") Held(game, Creature("Ox", cost: $"{{{held[3..]}}}"));
        Say(game, "target", "Plains|Stone|Four|Foe");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zones, Zone.Battlefield, Zone.Battlefield), (Zones(game, it, foe, four), In(game, land), In(game, own)));
    }

    [Theory]
    [InlineData("P0", true, 20, 18, 16)]
    [InlineData("P0", false, 20, 20, 20)]
    [InlineData("P0", true, 3, 20, 3)]
    public void Parnesse_counters_what_an_opponent_aims_at_you_unless_they_pay_4_life(string target, bool yes, int life, int mine, int theirs)
    {
        var game = Start(second: new Do(target, yes: yes));
        var it = Play(game, "Parnesse, the Subtle Brush", "{2}{U}{B}{R}");
        Assert.Equal("4/4", PT(game, it));
        game.ChangeLife(P1, life - 20, "test");
        Turn(game, P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal($"{mine}:{theirs}", Lives(game));
    }

    [Fact]
    public void Parnesse_guards_your_permanents_against_abilities_too_and_lets_your_own_spells_be()
    {
        var game = Start(new Do("Mine"), new Do("Mine", yes: false));
        Put(game, "Parnesse, the Subtle Brush");
        var (mine, warden) = (Mine(game), Put(game, "Ghost Warden", P1));
        game.Take(Abilities(game, warden, P1).Single(), P1);
        Settle(game);
        Assert.Equal("2/2", PT(game, mine));
        As(game, "Giant Growth", "{G}");
        Assert.Equal("5/5", PT(game, mine));
        game.Emit(new Untapped(warden));
        Say(game, "target", "Ghost Warden", P1);
        game.Take(Abilities(game, warden, P1).Single(), P1);
        Settle(game);
        Assert.Equal("2/2", PT(game, warden));
    }

    [Theory]
    [InlineData(true, 18, 12)]
    [InlineData(false, 20, 16)]
    public void Parnesse_lets_an_opponent_copy_the_spell_you_copy_and_pay_for_aiming_it_at_you(bool yes, int mine, int theirs)
    {
        var game = Start(new Do("Shock|P1"), new Do("P0", yes: yes));
        Put(game, "Parnesse, the Subtle Brush");
        As(game, "Shock", "{R}", settle: false);
        Say(game, "opponent", "P1");
        As(game, "Reverberate", "{R}{R}");
        Assert.Equal($"{mine}:{theirs}", Lives(game));
    }

    [Theory]
    [InlineData(true, "Ox", "Yak", "Forest")]
    [InlineData(false, "", "Forest", "Yak")]
    public void Spinner_of_Souls_may_dig_for_a_creature_when_another_dies_and_leaves_the_dead_where_it_is(bool yes, string hand, string top, string bottom)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Spinner of Souls", "{2}{G}");
        Only(game, "Forest Ox:2 Yak:1");
        var mine = Mine(game);
        Dies(game, mine);
        Assert.Equal((hand, Zone.Graveyard, top, bottom), (HandOf(game), In(game, mine), Tops(game, 1), Bottoms(game, 1)));
    }

    [Theory]
    [InlineData(true, 2, "Battlefield,Battlefield")]
    [InlineData(false, 2, "Graveyard,Graveyard")]
    public void All_Hallows_Eve_wakes_the_dead_only_when_its_own_counters_have_run_out(bool cast, int upkeeps, string zones)
    {
        var game = Start();
        var (mine, foe) = (Grave(game, Body("Ox")), Grave(game, Body("Cow"), P1));
        var it = cast ? As(game, "All Hallow's Eve", "{2}{B}{B}") : Exiled(game, Card("All Hallow's Eve"));
        Assert.Equal((Zone.Exile, cast ? 2 : 0), (In(game, it), Counters(game, it, "scream")));
        for (var i = 0; i < upkeeps; i++)
        {
            Assert.Equal("Graveyard,Graveyard", Zones(game, mine, foe));
            Turn(game, P0, Step.Upkeep);
        }
        Assert.Equal((zones, cast ? Zone.Graveyard : Zone.Exile), (Zones(game, mine, foe), In(game, it)));
    }

}
