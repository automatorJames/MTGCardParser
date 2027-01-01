using System.Collections.Immutable;
using System.Reflection;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// The positions a card is tried in once <see cref="CastCheck"/>'s plain board left it uncast or without effect: a board with permanents, graveyards, hands and
/// exiled cards of every kind; a turn in which everything asked about has happened; spells and abilities of both players on the stack; and each
/// step of a combat of either player, played by the engine. A card is held to do nothing only when it does nothing in any of them.
/// </summary>
static class Positions
{
    /// <summary>The cards of the rules file by name, for those a position uses.</summary>
    internal static Dictionary<string, CardDefinition> Known = [];

    internal static readonly string[] All =
        ["rich", "story", "your end", "story, later", "stack", "stack in their turn", "begin", "attack", "blocks", "after combat", "their begin", "attacked", "blocking", "after their combat", "poor", "few cards", "your upkeep", "their upkeep"];

    /// <summary>
    /// For a permanent besides: among permanents and cards of the subtypes its text names, its controller far ahead (life, speed, the monarch,
    /// the initiative, a dungeon), against a player with nothing but lands, on a board of lands alone, one whose abilities have each been used before, and one that has been there for a turn of each player, played out.
    /// </summary>
    internal static readonly string[] ForPermanents = [.. All, "kin", "ahead", "alone", "bare", "used", "turns"];

    /// <summary>How the players choose: the first two as castcheck's players do, then at random, for what hangs on the right target, color or mode.</summary>
    internal static readonly string[] Policies = [null, "ownside", "theirno", "odd", "random1", "random2", "random3", "random4", "random5", "random6"];

    /// <summary>Whether what the players are asked and answer is printed (a run about one card).</summary>
    internal static bool Aloud;

    /// <summary>The fewer of them tried with each position for a permanent, whose positions can't be kept.</summary>
    internal static readonly string[] Few = [null, "ownside", "theirno", "odd", "random1", "random2"];

    /// <summary>A position in which nothing more can be done: a fault of it, unless the card in it is what has its player lose (Phage, Transcendence).</summary>
    internal sealed class Lost(string why) : Exception(why);

    static readonly PlayerId You = new(0), They = new(1);

    /// <summary>
    /// Where a card was played by hand, its abilities shown to work by a test (its row, ok or fixed, in the ledger of the repository the check is run
    /// from: CARD-VALIDATION.md), or null. A lead on such a card says only that no position suits it, and is listed apart.
    /// </summary>
    internal static string PlayedByHand(string card) => _played.Value.GetValueOrDefault(card.Split(" // ")[0]);

    static readonly Lazy<Dictionary<string, string>> _played = new(() =>
    {
        var at = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (at is not null && !Directory.Exists(Path.Combine(at.FullName, "tools", "validate", "ledger")))
            at = at.Parent;
        var played = new Dictionary<string, string>();
        if (at is null)
            return played;
        foreach (var file in Directory.GetFiles(Path.Combine(at.FullName, "tools", "validate", "ledger"), "*.tsv").Order())
            foreach (var cells in File.ReadLines(file).Select(x => x.Split('\t')).Where(x => x.Length > 2 && x[1].Trim() is "ok" or "fixed"))
                played[cells[0].Trim().Split(" // ")[0]] = $"played by hand ({Path.GetFileNameWithoutExtension(file)}: {cells[2].Trim().Split([' ', ',', ';'])[0]})";
        return played;
    });

    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Answers as castcheck's player does, or at random; attacks and blocks with what it is told to.</summary>
    internal sealed class Player(string policy) : IDecisionMaker
    {
        static readonly CastCheck.EagerAgent _setup = new("frugal");
        readonly CastCheck.EagerAgent _eager = new(policy);
        readonly Random _random = policy?.StartsWith("random") == true ? new Random(policy[^1] - '0') : null;

        public List<ObjectId> Attacking = [];
        public List<(ObjectId Blocker, ObjectId Attacker)> Blocking = [];
        /// <summary>While the position is set up every choice is castcheck's.</summary>
        public bool Ready;
        /// <summary>While the position is set up: whether spells are aimed at players, or at what players have.</summary>
        public bool AtPlayers;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var answer = Answer(state, decision);
            if (Ready && Aloud)
                Console.WriteLine($"   {decision.Player} asked: {decision.Prompt} {(decision is ChooseTargets { } from ? string.Join(",", from.Candidates) : decision is ChooseOne one ? string.Join("|", one.Options) : "")} -> {(answer.Targets is { } to ? string.Join(",", to) : $"{answer.Index} {answer.Number} {answer.Yes}")}");
            return answer;
        }

        DecisionResponse Answer(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates.Where(Attacking.Contains));
                case ChooseBlockers blockers:
                    return new DecisionResponse(Blocks: [.. blockers.LegalBlocks.Where(Blocking.Contains)]);
            }
            if (!Ready)
                return decision is ChooseTargets aimed && AtPlayers && aimed.Candidates.FirstOrDefault(x => x.IsPlayer && x.Player != aimed.Player) is { IsPlayer: true } face ? DecisionResponse.Of([face]) : _setup.Decide(state, decision);
            // "Odd": what has the most counters, attachments, damage and words of its own first.
            if (policy == "odd" && decision is ChooseTargets { Candidates: var all } choosing)
                return DecisionResponse.Of(all.OrderByDescending(x => x.IsObject && state.Object(x.Object.Value) is { } thing ? Oddness(state, thing) : 0).Take(choosing.Max));
            if (_random is null)
                return _eager.Decide(state, decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(_ => _random.Next()).Take(_random.Next(3) == 0 ? Math.Max(targets.Min, Math.Min(1, targets.Max)) : targets.Max)),
                YesNo => new DecisionResponse(Yes: _random.Next(4) != 0),
                ChooseNumber number => new DecisionResponse(Number: _random.Next(2) == 0 ? number.Suggested ?? number.Max : _random.Next(number.Min, Math.Min(number.Max, number.Min + 8) + 1)),
                ChooseOne one when one.Options.Count > 0 => DecisionResponse.Choose(_random.Next(one.Options.Count)),
                _ => _eager.Decide(state, decision),
            };
        }
    }

    static int Oddness(GameState state, GameObject thing) =>
        3 * (thing.Counters?.Count ?? 0) + (thing.AttachedTo is null ? 0 : 2) + state.Battlefield.Count(x => x.AttachedTo == thing.Id) + (thing.Tapped ? 1 : 0) + (thing.Damage > 0 ? 1 : 0) + Math.Min(3, thing.Card.Abilities.Count);

    /// <summary>A spell of <paramref name="by"/>'s with one target, that one, put on the stack as it is cast.</summary>
    internal static void Aim(Game game, Func<CardDefinition, int, Zone, ObjectId> put, TargetRef at, PlayerId by, string with = "Giant Growth")
    {
        if (!Known.TryGetValue(with, out var card))
            return;
        var spell = put(card, by.Value, Zone.Hand);
        game.MoveToZone(spell, Zone.Stack, by);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, by, spell, StackKind.Spell, [.. card.Abilities.OfType<SpellAbility>().Select(x => x.Effect)], [at], Spell: spell, TargetCounts: [1])));
    }

    /// <summary>An ability of <paramref name="by"/>'s Rod of Ruin aimed there, put on the stack as it is activated.</summary>
    internal static void Point(Game game, TargetRef at, PlayerId by)
    {
        if (game.State.Battlefield.FirstOrDefault(x => x.Card.Name == "Rod of Ruin" && x.Controller == by) is { } rod)
            game.Emit(new AbilityActivated(new StackItem(game.State.NextStackId, by, rod.Id, StackKind.Activated, [.. rod.Card.Abilities.OfType<ActivatedAbility>().Select(x => x.Effect)], [at], Description: "Rod of Ruin", AbilityIndex: 0, TargetCounts: [1]), true));
    }

    /// <summary>
    /// The position of that name. <paramref name="enter"/> puts the card under test where it belongs before anything happens (a permanent sees the
    /// turn's events); <paramref name="policy"/> is how both players choose from then on.
    /// </summary>
    internal static (Game Game, Func<CardDefinition, int, Zone, ObjectId> Put) Arrange(string position, string policy, Func<Game, Func<CardDefinition, int, Zone, ObjectId>, ObjectId> enter = null)
    {
        Player[] players = [new(policy == "theirno" ? null : policy), new(policy == "theirno" ? "frugal" : policy == "ownside" ? null : policy)];
        var (game, put) = CastCheck.Board(agents: players, seed: 1 + Math.Max(0, Array.IndexOf(Policies, policy)), bare: true);
        game.CardNamed = name => Known.GetValueOrDefault(name);
        // (A position without a card under test is always the same, and so is the board a card comes to: played once, and after that taken as it was left.)
        if (enter is null && _kept.TryGetValue(position, out var whole))
        {
            TakeUp(game, whole);
            return (game, put);
        }
        var start = position is "poor" or "few cards" ? position : "rich";
        if (!_boards.TryGetValue(start, out var board))
        {
            var (first, puts) = CastCheck.Board(agents: [new Player(null), new Player(null)]);
            if (position == "poor")
                Poor(first, puts);
            else
                Rich(first, puts, cards: position != "few cards");
            for (var turn = 1; turn <= 9; turn++)
                first.Emit(new TurnBegan(turn, turn % 2 == 1 ? You : They));
            first.Emit(new SummoningSicknessCleared(You));
            first.Emit(new SummoningSicknessCleared(They));
            first.Emit(new StepBegan(Step.Main1, You));
            Settle(first);
            _boards[start] = board = first;
        }
        TakeUp(game, board);
        foreach (var player in players)
            player.Ready = false;
        var tested = enter?.Invoke(game, put);
        game.Emit(new SummoningSicknessCleared(You));
        Settle(game);

        var theirs = position is "stack in their turn" or "their begin" or "their upkeep" or "attacked" or "blocking" or "after their combat";
        if (theirs)
        {
            game.Emit(new TurnBegan(10, They));
            game.Emit(new SummoningSicknessCleared(They));
            Begin(game, position == "their begin" ? Step.BeginCombat : position == "their upkeep" ? Step.Upkeep : Step.Main1, They);
        }
        switch (position)
        {
            case "story" or "story, later":
                Story(game, put, players);
                // (Cards cast and lands played in an earlier turn: the next turn of yours.)
                if (position == "story, later")
                {
                    game.Emit(new TurnBegan(10, They));
                    game.Emit(new TurnBegan(11, You));
                    Begin(game, Step.Main1, You);
                }
                break;
            case "stack" or "stack in their turn":
                Stack(game, put, players);
                break;
            case "your end" or "your upkeep":
                Begin(game, position == "your end" ? Step.End : Step.Upkeep, You);
                break;
            case "kin" when tested is { } alike:
                Kin(game, put, game.State.Object(alike).Card);
                if (game.State.Object(alike) is { Zone: Zone.Battlefield } grown && Characteristics.Of(game.State, grown).IsCreature)
                    game.Emit(new CountersChanged(alike, "+1/+1", 3));
                break;
            case "ahead":
                game.Emit(new LifeChanged(You, 30, "set up"));
                game.Emit(new SpeedChanged(You, 4, game.State.Turn));
                game.Emit(new BecameMonarch(You));
                game.Emit(new TookInitiative(You));
                game.Emit(new DungeonCompleted(You, "Lost Mine of Phandelver"));
                game.Emit(new DesignationGained(You, "CitysBlessing"));
                // (A station under test has every row it may have.)
                if (tested is { } station && game.State.Object(station) is { Zone: Zone.Battlefield } stationed && stationed.Card.Keywords.Contains("Station"))
                    game.Emit(new CountersChanged(station, "charge", 20));
                // (The card under test, a creature, wears an Equipment and an Aura.)
                if (tested is { } wearer && game.State.Object(wearer) is { Zone: Zone.Battlefield } worn && Characteristics.Of(game.State, worn).IsCreature)
                {
                    game.Emit(new Attached(game.State.Battlefield.First(x => x.Card.Name == "Equipment").Id, wearer));
                    if (Known.TryGetValue("Holy Strength", out var aura))
                        game.Emit(new Attached(put(aura, 0, Zone.Battlefield), wearer));
                }
                Settle(game);
                for (var i = 0; i < 2; i++)
                    foreach (var basic in CastCheck._basics)
                        put(CastCheck.Basic(basic) with { Supertypes = ["Basic", "Snow"] }, 0, Zone.Battlefield);
                var top = put(Creature("Snow on Top", "{1}{G}", 2, 2, "Bear") with { Supertypes = ["Snow"] }, 0, Zone.Library);
                game.Emit(new LibraryShuffled(You, [top, .. game.State.Player(You).Library.Where(x => x != top)]));
                break;
            case "alone" or "bare":
                foreach (var thing in game.State.All.Where(x => (x.Owner == They || position == "bare" && x.Id != tested && x.AttachedTo != tested) && (x.Zone == Zone.Battlefield && !x.Card.IsLand || x.Zone is Zone.Hand or Zone.Graveyard)).ToList())
                    game.MoveToZone(thing.Id, thing.IsToken ? Zone.Graveyard : Zone.Library, thing.Owner);
                if (position == "bare")
                    foreach (var tired in game.State.Battlefield.Where(x => x.Controller == You && x.Card.IsLand && x.Id != tested).ToList())
                        game.Tap(tired.Id);
                Settle(game);
                break;
            case "used" when tested is { } used:
                Use(game, players, used);
                break;
            case "turns" when tested is { } lasting:
                Story(game, put, players);
                players[You.Value].Attacking = [lasting, .. game.State.Battlefield.Where(x => x.Controller == You && x.Card.Name is "Champion" or "Kindred 1" or "Bears").Select(x => x.Id)];
                Spared(game, () =>
                {
                    game.PlayTurn(They);
                    game.PlayTurn(You);
                });
                game.Emit(new TurnBegan(game.State.Turn + 1, They));
                game.Emit(new TurnBegan(game.State.Turn + 1, You));
                game.Emit(new SummoningSicknessCleared(You));
                Begin(game, Step.Main1, You);
                break;
            case "begin":
                Begin(game, Step.BeginCombat, You);
                break;
            case "attack" or "blocks" or "after combat" or "attacked" or "blocking" or "after their combat":
                Combat(game, players, tested, theirs ? They : You, position is "attack" or "attacked" ? Step.DeclareAttackers : position is "blocks" or "blocking" ? Step.DeclareBlockers : Step.Main2);
                break;
        }
        foreach (var player in players)
            player.Ready = true;
        if (new[] { You, They }.Any(x => game.State.Player(x).Lost))
            throw new Lost($"a player has lost before the card is tried {position}");
        game.Emit(new PriorityGiven(You));
        if (enter is null)
            _kept[position] = Again(game, null).Game;
        return (game, put);
    }

    /// <summary>A game standing where another stands, for other players to go on from: the state is never changed, only replaced.</summary>
    internal static (Game Game, Func<CardDefinition, int, Zone, ObjectId> Put) Again(Game stands, string policy)
    {
        Player[] players = [new(policy == "theirno" ? null : policy), new(policy == "theirno" ? "frugal" : policy == "ownside" ? null : policy)];
        var (game, put) = CastCheck.Board(agents: players, seed: 1 + Math.Max(0, Array.IndexOf(Policies, policy)), bare: true);
        game.CardNamed = name => Known.GetValueOrDefault(name);
        TakeUp(game, stands);
        return (game, put);
    }

    static void TakeUp(Game game, Game stands)
    {
        typeof(Game).GetProperty(nameof(Game.State)).SetValue(game, stands.State);
        var log = (List<GameEvent>)typeof(Game).GetField("_log", Hidden).GetValue(game);
        log.Clear();
        log.AddRange(stands.Log);
        // (What the game's start set off has nothing to do with it.)
        foreach (var field in new[] { "_pending", "_tappedForMana" })
            (typeof(Game).GetField(field, Hidden).GetValue(game) as System.Collections.IList)?.Clear();
        foreach (var player in (IEnumerable<IDecisionMaker>)typeof(Game).GetField("_agents", Hidden).GetValue(game))
            ((Player)player).Ready = true;
    }

    static readonly Dictionary<string, Game> _kept = [], _boards = [];

    /// <summary>The words of some vocabulary the card's abilities name.</summary>
    internal static IEnumerable<(string Word, string Vocabulary)> Named(CardDefinition card)
    {
        var nodes = card.Abilities.SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).ToList();
        return nodes.OfType<Term>().Select(x => (x.Value, x.Vocabulary)).Concat(nodes.OfType<Qualifier>().Select(x => (x.Quality, x.Vocabulary))).Where(x => x.Vocabulary is not null).Distinct();
    }

    /// <summary>Five permanents of each subtype the card's text names for you and one for them, tokens all of them, and a card of it in each other zone.</summary>
    static void Kin(Game game, Func<CardDefinition, int, Zone, ObjectId> put, CardDefinition card)
    {
        foreach (var (word, kind) in Named(card))
        {
            var (type, size) = kind switch
            {
                "CreatureType" => ("Creature", 2), "ArtifactType" => ("Artifact", 0), "LandType" => ("Land", 0), "EnchantmentType" or "PermanentSubtype" => ("Enchantment", 0), "PlaneswalkerType" => ("Planeswalker", 0),
                _ => (null, 0),
            };
            if (type is null)
                continue;
            CardDefinition One(string name) => type == "Planeswalker" ? Walker(name, "{3}{U}") with { Subtypes = [word] } : type == "Creature" ? Creature(name, "{1}{G}", size, size, word) : CastCheck.Vanilla(name, type == "Land" ? "" : "{1}", [type]) with { Subtypes = [word] };
            for (var i = 0; i < 6; i++)
                // (The first of them with an ability to activate.)
                put(One($"{word} {i}") with { IsToken = type == "Creature", Abilities = i == 0 && Known.TryGetValue("Merfolk Looter", out var looter) ? looter.Abilities : [] }, i < 5 ? 0 : 1, Zone.Battlefield);
            foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Library })
                for (var p = 0; p < 2; p++)
                    put(One($"{word} in {zone} {p}"), p, zone);
        }
        // What is named: the real card of that name, or a legendary artifact creature called so.
        foreach (var name in card.Abilities.SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).OfType<Named>().SelectMany(x => (x.Or ?? []).Prepend(x.Name)).Distinct().Take(6))
        {
            var proper = name is null || name.Contains("this", StringComparison.OrdinalIgnoreCase) ? card.Name : string.Join(" ", name.Split(' ').Select(x => x.Length > 0 ? char.ToUpperInvariant(x[0]) + x[1..] : x));
            var one = proper == card.Name ? card : Known.Values.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Legend(Creature(proper, "{2}", 2, 2)) with { Types = ["Artifact", "Creature"] };
            foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Library, Zone.Battlefield })
                if (zone != Zone.Battlefield || one != card)
                    put(one, 0, zone);
        }
        // Creatures that are something besides, in each zone; a legendary permanent, a Room.
        foreach (var zone in new[] { Zone.Hand, Zone.Graveyard, Zone.Library, Zone.Battlefield })
        {
            put(Creature("Golem", "{2}", 2, 2, "Golem") with { Types = ["Artifact", "Creature"] }, 0, zone);
            put(Creature("Nymph", "{1}{W}", 2, 2, "Nymph") with { Types = ["Enchantment", "Creature"] }, 0, zone);
            put(Legend(CastCheck.Vanilla("Regalia", "{2}", ["Artifact"])), 0, zone);
        }
        game.Emit(new SummoningSicknessCleared(You));
        Settle(game);
    }

    /// <summary>Each activated ability of the permanent used in turn, twice over, as far as it is offered: levels gained, cards exiled with it, counters put on it.</summary>
    static void Use(Game game, Player[] players, ObjectId id)
    {
        foreach (var player in players)
            player.Ready = true;
        for (var i = 0; i < 2 * (game.State.Object(id)?.Card.Abilities.Count ?? 0) && game.State.Object(id) is { Zone: Zone.Battlefield } it; i++)
        {
            if (it.Tapped)
                game.Untap(id);
            game.Emit(new PriorityGiven(You));
            if (game.LegalActions(You).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == id && x.Index == i % it.Card.Abilities.Count) is not { } action
                || it.Card.Abilities.ElementAtOrDefault(action.Index) is ActivatedAbility { Costs: var costs } && costs.SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).OfType<Sacrifice>().Any())
                continue;
            game.Take(action, You);
            Settle(game);
        }
        if (game.State.Object(id) is { Tapped: true, Zone: Zone.Battlefield })
            game.Untap(id);
        foreach (var land in game.State.Battlefield.Where(x => x.Controller == You && x.Tapped && x.Card.IsLand).ToList())
            game.Untap(land.Id);
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Begin(Game game, Step step, PlayerId whose)
    {
        game.Emit(new StepBegan(step, whose));
        Settle(game);
    }

    /// <summary>Resolves the top of the stack until <paramref name="item"/> has left it (what triggered on it first).</summary>
    internal static void ResolveOne(Game game, int item)
    {
        game.CheckStateAndTriggers();
        ResolveAbove(game, game.State.Stack.TakeWhile(x => x.Id != item).Select(x => x.Id).ToHashSet());
    }

    /// <summary>What is on the stack above those resolves, and what that sets off.</summary>
    internal static void ResolveAbove(Game game, HashSet<int> below)
    {
        game.CheckStateAndTriggers();
        var resolve = typeof(Game).GetMethod("ResolveTop", Hidden).CreateDelegate<Action>(game);
        for (var i = 0; i < 60 && game.State.Stack.Count > 0 && !below.Contains(game.State.Stack[^1].Id); i++)
        {
            resolve();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>An Aura or Equipment put onto the battlefield is put on something: an Aura on the first thing it can enchant.</summary>
    internal static void Wear(Game game, CardDefinition card, ObjectId id)
    {
        if (!card.Subtypes.Contains("Aura") && !card.Subtypes.Contains("Equipment") || game.State.Object(id) is not { Zone: Zone.Battlefield, AttachedTo: null })
            return;
        var source = game.State.Object(id);
        var filter = (card.Abilities.OfType<EnchantAbility>().FirstOrDefault()?.Target as ObjectSelector)?.Filter;
        if (card.Subtypes.Contains("Aura") && filter is null && card.Abilities.OfType<EnchantAbility>().Any())
        {
            game.Emit(new Attached(id, null, They));
            return;
        }
        if (game.State.Battlefield.Where(x => x.Id != id).OrderBy(x => x.Card.Name == "Bears" ? 0 : 1).FirstOrDefault(x =>
                filter is null ? x.Controller == You && Characteristics.Of(game.State, x).IsCreature : Filters.Matches(game.State, filter, x, source.Controller, id)) is { } wearer)
            game.Emit(new Attached(id, wearer.Id));
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes) =>
        CastCheck.Vanilla(name, cost, ["Creature"], power, toughness) with { Subtypes = [.. subtypes] };

    static CardDefinition Legend(CardDefinition card) => card with { Supertypes = ["Legendary"] };

    static CardDefinition Walker(string name, string cost) => Legend(CastCheck.Vanilla(name, cost, ["Planeswalker"]) with { Loyalty = 5, Subtypes = ["Jace", "Gideon", "Chandra", "Liliana", "Teferi", "Elspeth", "Rowan"] });

    /// <summary>Creature types of which cards ask for one, spread over a few creatures so that "non-Elf" finds something too.</summary>
    static readonly string[][] _kinds =
    [
        ["Elf", "Zombie", "Dragon", "Knight", "Ally", "Cleric", "Artificer", "Scout", "Mercenary"],
        ["Vampire", "Kithkin", "Dinosaur", "Pirate", "Faerie", "Rogue", "Eldrazi", "Wolf", "Horror", "TimeLord", "Warrior"],
        ["Merfolk", "Sliver", "Soldier", "Rebel", "Angel", "Samurai", "Ninja", "Shaman", "Giant", "Villain", "Mount"],
    ];

    static void Rich(Game game, Func<CardDefinition, int, Zone, ObjectId> put, bool cards)
    {
        for (var p = 0; p < 2; p++)
        {
            var who = p == 0 ? "" : "Their ";
            for (var i = 0; i < _kinds.Length; i++)
                put(Creature(who + "Kindred " + (i + 1), new[] { "{3}{G}", "{2}{R}", "{1}{W}" }[i], 4 - i, 5 - i, _kinds[i]), p, Zone.Battlefield);
            put(Legend(Creature(who + "Champion", "{1}{W}{U}", 5, 5, "Human", "Hero")), p, Zone.Battlefield);
            put(Creature(who + "Wall", "{1}{W}", 0, 4, "Wall") with { Abilities = [new KeywordLine([new KeywordInstance("Defender")])], Keywords = ["Defender"] }, p, Zone.Battlefield);
            put(Creature(who + "Squire", "{W}", 1, 2, "Human", "Soldier"), p, Zone.Battlefield);
            put(Creature(who + "Spirit Token", "", 1, 1, "Spirit") with { IsToken = true }, p, Zone.Battlefield);
            put(Creature(who + "Rider", "{1}{R}", 2, 2, "Human") with { Abilities = [new KeywordLine([new KeywordInstance("Horsemanship")])], Keywords = ["Horsemanship"] }, p, Zone.Battlefield);
            put(Creature(who + "Yeti", "{1}{R}", 2, 2, "Yeti") with { Supertypes = ["Snow"] }, p, Zone.Battlefield);
            var relic = put(CastCheck.Vanilla(who + "Equipment", "{1}", ["Artifact"]) with { Subtypes = ["Equipment"] }, p, Zone.Battlefield);
            put(Creature(who + "Vehicle", "{2}", 3, 3) with { Types = ["Artifact"], Subtypes = ["Vehicle"] }, p, Zone.Battlefield);
            foreach (var kind in new[] { "Food", "Clue", "Treasure" })
                put(CastCheck.Vanilla(who + kind, "{1}", ["Artifact"]) with { Subtypes = [kind] }, p, Zone.Battlefield);
            put(Walker(who + "Walker", "{3}{U}"), p, Zone.Battlefield);
            put(CastCheck.Vanilla(who + "Saga", "{2}{B}", ["Enchantment"]) with { Subtypes = ["Shrine"] }, p, Zone.Battlefield);
            // A land of several nonbasic types; creatures with shadow and with phasing; color words, land types and creature types in rules text.
            put(CastCheck.Vanilla(who + "Gate", "", ["Land"]) with { Subtypes = ["Gate", "Cave", "Desert", "Locus"] }, p, Zone.Battlefield);
            foreach (var name in new[] { "Dauthi Slayer", "Sandbar Crocodile", "White Knight", "Bog Wraith", "Goblin King", "Llanowar Elves", "Birds of Paradise", "Merfolk Looter", "Rod of Ruin" })
                if (Known.TryGetValue(name, out var real))
                    put(real, p, Zone.Battlefield);
            ObjectId On(string name) => game.State.Battlefield.First(x => (x.Card.Name == name || x.Card.Name == "Their " + name) && x.Controller.Value == p).Id;
            game.Emit(new Attached(relic, On(who + "Squire")));
            foreach (var (aura, on) in new[] { ("Holy Strength", "Bears"), ("Pacifism", "Construct") })
                if (Known.TryGetValue(aura, out var real))
                    game.Emit(new Attached(put(real, p, Zone.Battlefield), On(on)));
            if (Known.TryGetValue("Wild Growth", out var growth))
                game.Emit(new Attached(put(growth, p, Zone.Battlefield), On("Nonbasic")));
            if (Known.TryGetValue("Battering Craghorn", out var morph))
            {
                put(morph, p, Zone.Battlefield);
                game.Emit(new TurnedFace(put(morph, p, Zone.Battlefield), true));
            }
            foreach (var kind in new[] { "charge", "time", "+1/+1" })
                game.Emit(new CountersChanged(On("Totem"), kind, 2));
            foreach (var kind in new[] { "time", "stun", "flying" })
                game.Emit(new CountersChanged(On("Skyward"), kind, 1));
            game.Emit(new CountersChanged(On("Kindred 1"), "-1/-1", 1));
            game.Emit(new CountersChanged(On("Skyward"), "+1/+1", 2));
            for (var i = 0; i < (p == 0 ? 2 : 6); i++)
                foreach (var basic in CastCheck._basics)
                    put(CastCheck.Basic(basic) with { Supertypes = p == 0 && i == 0 ? ["Basic", "Snow"] : ["Basic"] }, p, Zone.Battlefield);
            for (var i = 0; i < 4; i++)
                if (Known.TryGetValue("Wastes", out var wastes))
                    put(wastes, p, Zone.Battlefield);
            game.Emit(new EnergyChanged(new PlayerId(p), 10));
            game.Emit(new PoisonChanged(new PlayerId(p), 2));
            if (Known.TryGetValue("Think Twice", out var flashback))
                put(flashback, p, Zone.Exile);
            put(Creature(who + "Sideboard Eldrazi", "{5}", 5, 5, "Eldrazi"), p, Zone.Outside);
            put(CastCheck.Vanilla(who + "Sideboard Trick", "{U}", ["Instant"]), p, Zone.Outside);
            put(Creature(who + "Exiled", "{5}", 5, 5, "Eldrazi"), p, Zone.Exile);
            if (Known.TryGetValue("Ancestral Vision", out var suspended))
                game.Emit(new CountersChanged(put(suspended, p, Zone.Exile), "time", 2));
            if (!cards)
                continue;
            Cards(put, p, who, Zone.Graveyard);
            Cards(put, p, who, Zone.Hand);
            // Two of a name and a nonbasic land in hand; cards of each kind on top of the library, a creature first.
            put(CastCheck.Vanilla(who + "Held Red Card", "{R}", ["Sorcery"]), p, Zone.Hand);
            put(CastCheck.Vanilla(who + "Held Gate", "", ["Land"]) with { Subtypes = ["Gate"] }, p, Zone.Hand);
            put(CastCheck.Vanilla(who + "Held Trap", "{1}{U}", ["Instant"]) with { Subtypes = ["Trap"] }, p, Zone.Hand);
            var library = game.State.Player(new PlayerId(p)).Library.ToHashSet();
            Cards(put, p, who + "Top ", Zone.Library);
            var order = game.State.Player(new PlayerId(p)).Library;
            game.Emit(new LibraryShuffled(new PlayerId(p), [.. order.Where(x => !library.Contains(x)), .. order.Where(library.Contains)]));
        }
        // You have a few creatures more.
        put(Creature("Recruit", "{1}{G}", 2, 2, "Elf", "Vampire"), 0, Zone.Battlefield);
        put(Creature("Shade", "{1}{U}{B}", 2, 2, "Vampire") with { Abilities = [new KeywordLine([new KeywordInstance("Flying")])], Keywords = ["Flying"] }, 0, Zone.Battlefield);
        // You are behind in life, they ahead of where they began.
        game.Emit(new LifeChanged(You, -4, "set up"));
        game.Emit(new LifeChanged(They, 2, "set up"));
    }

    static void Cards(Func<CardDefinition, int, Zone, ObjectId> put, int p, string who, Zone zone)
    {
        who += zone == Zone.Hand ? "Held " : zone == Zone.Library ? "" : "Old ";
        for (var i = 0; i < _kinds.Length; i++)
            put(Creature(who + "Kindred " + (i + 1), new[] { "{1}{G}", "{2}{R}", "{1}{W}" }[i], 2, 2, [.. _kinds[i], .. i == 0 ? new[] { "Goblin" } : []]), p, zone);
        put(Legend(Creature(who + "Champion", "{1}{W}{U}", 5, 5, "Human", "Hero")), p, zone);
        put(CastCheck.Vanilla(who + "Blue Card", "{1}{U}", ["Sorcery"]), p, zone);
        put(CastCheck.Vanilla(who + "Red Card", "{R}", ["Sorcery"]), p, zone);
        put(CastCheck.Vanilla(who + "Black Card", "{B}", ["Enchantment"]), p, zone);
        put(CastCheck.Vanilla(who + "Blue Trick", "{U}", ["Instant"]), p, zone);
        put(Walker(who + "Walker", "{3}{U}"), p, zone);
        put(CastCheck.Basic("Island"), p, zone);
        foreach (var name in new[] { "Glacial Ray", "Holy Strength", "Bonesplitter", "Think Twice" })
            if (Known.TryGetValue(name, out var real))
                put(real, p, zone);
    }

    /// <summary>A bare board: one hand card, no creatures of yours, an opponent with two; for what asks for less of something, or for nothing.</summary>
    static void Poor(Game game, Func<CardDefinition, int, Zone, ObjectId> put)
    {
        foreach (var thing in game.State.All.Where(x => x.Owner == You && (x.Zone == Zone.Battlefield && !x.Card.IsLand || x.Zone is Zone.Hand or Zone.Graveyard)).ToList())
            game.MoveToZone(thing.Id, thing.IsToken ? Zone.Graveyard : Zone.Library, You);
        foreach (var basic in CastCheck._basics)
            for (var i = 0; i < 6; i++)
                put(CastCheck.Basic(basic), i < 2 ? 0 : 1, Zone.Battlefield);
        game.Emit(new LifeChanged(You, -16, "set up"));
    }

    static ObjectId Cast(Game game, Func<CardDefinition, int, Zone, ObjectId> put, CardDefinition card, int player, Zone from = Zone.Hand)
    {
        var id = put(card, player, from);
        var who = new PlayerId(player);
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(who, color, 3));
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == id) ?? new CastSpell(id), who);
        game.CheckStateAndTriggers();
        game.Emit(new PoolEmptied(who));
        return id;
    }

    /// <summary>Spells of both players, real ones with targets among them, and below them abilities of both.</summary>
    static void Stack(Game game, Func<CardDefinition, int, Zone, ObjectId> put, Player[] players)
    {
        for (var p = 0; p < 2; p++)
        {
            var who = p == 0 ? "" : "Their ";
            // "When this creature enters, you gain 3 life", and a creature's "{T}: draw a card, then discard a card".
            if (Known.TryGetValue("Venerable Monk", out var monk))
                put(monk, p, Zone.Battlefield);
            game.CheckStateAndTriggers();
            var player = new PlayerId(p);
            foreach (var color in Enum.GetValues<Color>())
                game.Emit(new ManaAdded(player, color, 2));
            foreach (var source in new[] { "Merfolk Looter", "Rod of Ruin" })
            {
                game.Emit(new PriorityGiven(player));
                if (game.LegalActions(player).OfType<ActivateAbility>().FirstOrDefault(x => game.State.Object(x.Source).Card.Name == source) is { } use)
                    game.Take(use, player);
            }
            game.Emit(new PoolEmptied(player));
            foreach (var spell in new[]
            {
                Creature(who + "Spirit Spell", "{1}{W}", 2, 2, "Spirit"), Legend(Creature(who + "Gold Spell", "{3}{G}{W}", 5, 5, "Human", "Elf")), CastCheck.Vanilla(who + "Colorless Spell", "{2}", ["Artifact"]),
                Walker(who + "Walker Spell", "{2}{B}"), CastCheck.Vanilla(who + "Black Spell", "{B}", ["Sorcery"]), CastCheck.Vanilla(who + "Enchantment Spell", "{2}{G}", ["Enchantment"]),
            })
                Cast(game, put, spell, p);
            foreach (var name in new[] { "Pacifism", "Glacial Ray", "Unsummon", "Lava Spike", "Stone Rain", "Lightning Bolt", "Opt" })
                if (Known.TryGetValue(name, out var real))
                {
                    players[p].AtPlayers = name == "Lava Spike";
                    Cast(game, put, real, p);
                }
            players[p].AtPlayers = false;
            if (Known.TryGetValue("Think Twice", out var flashback))
                Cast(game, put, flashback, p, Zone.Graveyard);
        }
    }

    /// <summary>A turn of yours in which much has happened: spells of each kind by both, damage by and to each, creatures dead, cards discarded, cycled, milled and drawn.</summary>
    static void Story(Game game, Func<CardDefinition, int, Zone, ObjectId> put, Player[] players)
    {
        for (var p = 1; p >= 0; p--)
        {
            players[p].AtPlayers = true;
            var player = new PlayerId(p);
            foreach (var name in new[] { "Lightning Bolt", "Lava Spike", "Lava Spike", "Opt", "Glacial Ray" })
                if (Known.TryGetValue(name, out var real))
                {
                    Cast(game, put, real, p);
                    Settle(game);
                }
            if (Known.TryGetValue("Think Twice", out var flashback))
            {
                Cast(game, put, flashback, p, Zone.Graveyard);
                Settle(game);
            }
            // (Lava Spike and the like may have been put elsewhere by what the card under test does.)
            if (game.State.Battlefield.FirstOrDefault(x => x.Card.Name == "Rod of Ruin" && x.Controller == player) is { } rod)
            {
                game.DealDamage(rod.Id, TargetRef.Of(player == You ? They : You), 1, false);
                game.DealDamage(rod.Id, TargetRef.Of(player), 1, false);
                foreach (var hurt in game.State.Battlefield.Where(x => x.Card.Name.EndsWith("Champion") || x.Card.Name.EndsWith("Kindred 1")).ToList())
                    game.DealDamage(rod.Id, TargetRef.Of(hurt.Id), 1, false);
            }
            foreach (var (name, zone) in new[] { ("Lost Soul", Zone.Battlefield), ("Lost Cause", Zone.Battlefield) })
                game.Destroy(put(Creature(p == 0 ? name : "Their " + name, "{1}{B}", 2, 2, "Human", "Spirit", "Rogue", "Goblin"), p, zone));
            game.Sacrifice(player, put(CastCheck.Vanilla("Lost Relic", "{1}", ["Artifact"]), p, Zone.Battlefield));
            Settle(game);
            game.Discard(player, put(Creature("Lost Card", "{1}{U}", 2, 2, "Beast"), p, Zone.Hand));
            if (Known.TryGetValue("Censor", out var cycler))
            {
                var id = put(cycler, p, Zone.Hand);
                game.Emit(new ManaAdded(player, Color.Blue, 1));
                game.Emit(new PriorityGiven(player));
                if (game.LegalActions(player).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == id) is { } cycle)
                    game.Take(cycle, player);
            }
            Settle(game);
            if (game.State.Player(player).Library is [var top, ..])
            {
                game.Emit(new Milled(player, top));
                game.MoveToZone(top, Zone.Graveyard, player);
            }
            game.Emit(new LifeChanged(player, 4, "set up"));
            Cast(game, put, Creature("Cast Elf", "{G}", 1, 1, "Elf"), p);
            Settle(game);
            foreach (var tired in game.State.Battlefield.Where(x => x.Controller == player && x.Card.IsLand).Take(3).ToList())
                game.Tap(tired.Id);
            players[p].AtPlayers = false;
        }
        var land = put(CastCheck.Basic("Forest"), 0, Zone.Hand);
        game.Emit(new PriorityGiven(You));
        game.Take(new PlayLand(land), You);
        Settle(game);
    }

    /// <summary>A combat run by the engine: some creatures attack, the first two are blocked; up to <paramref name="until"/>.</summary>
    static void Combat(Game game, Player[] players, ObjectId? tested, PlayerId active, Step until)
    {
        var other = active == You ? They : You;
        ObjectId[] Of(PlayerId who, params string[] names) => [.. names.Select(n => game.State.Battlefield.FirstOrDefault(x => x.Controller == who && (x.Card.Name == n || x.Card.Name == "Their " + n))).Where(x => x is not null).Select(x => x.Id)];
        var attackers = players[active.Value].Attacking = [.. Of(active, "Champion", "Kindred 1", "Kindred 2", "Construct", "Skyward", "Grunt", "Bears", "Squire"), .. game.State.Battlefield.Where(x => x.Controller == active && x.Card.Name is "Spirit Token" or "Their Spirit Token").Select(x => x.Id).Take(1)];
        List<ObjectId> blockers = [.. Of(other, "Wall", "Kindred 2", "Kindred 3")];
        // (An Aura or Equipment: what wears it.)
        if (tested is { } attached && game.State.Object(attached)?.AttachedTo is { } bearer)
            tested = bearer;
        // The card under test, if it can: blocked, or unblocked where the combat goes on to its damage; in their combat it blocks.
        if (tested is { } there)
            attackers.Remove(there);
        if (tested is { } card && active == You)
            attackers.Insert(until == Step.Main2 ? Math.Min(2, attackers.Count) : 0, card);
        else if (tested is { } blocker)
            blockers.Insert(0, blocker);
        if (attackers.Count >= 2)
            players[other.Value].Blocking = [.. blockers.Select((x, i) => (x, attackers[i % 2 == 0 ? 0 : 1]))];
        var begin = typeof(Game).GetMethod("BeginStep", Hidden).CreateDelegate<Action<Step>>(game);
        Spared(game, () =>
        {
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat, Step.Main2 })
            {
                begin(step);
                Settle(game);
                if (step == until)
                    break;
            }
        });
    }

    /// <summary>Plays with life to spare, for nobody is to die of it: a player who has lost does nothing any more, and nor does what they cast.</summary>
    static void Spared(Game game, Action play)
    {
        const int spare = 200;
        foreach (var player in new[] { You, They })
            game.Emit(new LifeChanged(player, spare, "set up"));
        play();
        foreach (var player in new[] { You, They })
            game.Emit(new LifeChanged(player, -Math.Min(spare, game.State.Player(player).Life - 3), "set up"));
    }
}
