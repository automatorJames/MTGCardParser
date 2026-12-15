using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// <c>simulate rules.jsonl [games] [seed]</c>: plays games between random decks of the corpus's executable cards, with
/// random agents, and reports what went wrong - exceptions grouped by where they were thrown, with a deck seed to
/// replay - and what the engine skipped at run time though the interpret report counted it executable.
/// </summary>
static class Simulate
{
    /// <summary>
    /// What a state at rest gets wrong: each card in its owner's list of the zone it says it's in, once; a token only on the
    /// battlefield or the stack; an attached permanent attached to something there; no creature with 0 or less toughness.
    /// </summary>
    /// <param name="atPriority">As a player gets priority: the state-based actions (704.5) have left nothing for themselves to do.</param>
    internal static IEnumerable<(string Kind, string Example)> Inconsistencies(GameState state, bool atPriority = false)
    {
        if (atPriority)
        {
            foreach (var player in state.Players.Where(x => !x.Lost))
            {
                if (player.Life <= 0 && !Game.OutcomeBarred(state, player.Id, "Lose", forLife: true))
                    yield return ("a player at 0 or less life still in the game", $"{player.Id} at {player.Life}");
                if (player.Poison >= 10 && !Game.OutcomeBarred(state, player.Id, "Lose"))
                    yield return ("a player with ten poison counters still in the game", $"{player.Id} at {player.Poison}");
            }
            var permanents = state.Battlefield.Select(x => (Object: x, Traits: Characteristics.Of(state, x))).ToList();
            foreach (var (obj, traits) in permanents)
            {
                if (traits.IsCreature && traits.Toughness > 0 && obj.Damage > 0 && obj.Damage >= Game.LethalThreshold(traits) && !traits.Cant("LethalDamageFromMultipleSources") && !traits.HasKeyword("Indestructible"))
                    yield return ("a creature with lethal damage", $"{obj.Card.Name} #{obj.Id.Value} ({traits.Power}/{traits.Toughness}, {obj.Damage} damage)");
                if (traits.Types.Contains("Planeswalker") && obj.Counters?.GetValueOrDefault("loyalty") is null or <= 0 && !Game.ExemptFromZeroLoyalty(state, obj))
                    yield return ("a planeswalker with no loyalty", $"{obj.Card.Name} #{obj.Id.Value}");
                if (traits.Subtypes.Contains("Aura") && obj.AttachedTo is null && obj.AttachedToPlayer is null)
                    yield return ("an aura attached to nothing", $"{obj.Card.Name} #{obj.Id.Value}");
                if (traits.Subtypes.Contains("Equipment") && obj.AttachedTo is { } equipped && permanents.FirstOrDefault(x => x.Object.Id == equipped).Traits is { IsCreature: false })
                    yield return ("equipment attached to a noncreature", $"{obj.Card.Name} #{obj.Id.Value} on {state.Object(equipped)?.Card.Name} #{equipped.Value} ({string.Join(" ", permanents.First(x => x.Object.Id == equipped).Traits.Types)}{(state.Object(equipped)?.FaceDown == true ? ", face down" : "")})");
                if (obj.Counters?.GetValueOrDefault("+1/+1") > 0 && obj.Counters?.GetValueOrDefault("-1/-1") > 0)
                    yield return ("+1/+1 and -1/-1 counters together", $"{obj.Card.Name} #{obj.Id.Value}");
            }
            foreach (var legends in permanents.Where(x => x.Traits.Supertypes?.Contains("Legendary") == true && !x.Object.FaceDown)
                         .GroupBy(x => (x.Object.Controller, x.Object.Card.Name)).Where(x => x.Count() > 1))
                yield return ("two legendary permanents of one name and controller", $"{legends.Key.Name} ×{legends.Count()} for {legends.Key.Controller}");
        }
        Zone[] listed = [Zone.Library, Zone.Hand, Zone.Graveyard, Zone.Exile];
        var seen = new HashSet<ObjectId>();
        foreach (var player in state.Players)
            foreach (var zone in listed)
                foreach (var id in player.ZoneList(zone))
                {
                    if (!seen.Add(id))
                        yield return ("listed twice", $"#{id.Value} in {player.Id}'s {zone}");
                    if (state.Object(id) is not { } obj)
                        yield return ("listed but gone", $"#{id.Value} in {player.Id}'s {zone}");
                    else if (obj.Zone != zone || obj.Owner != player.Id)
                        yield return ($"listed in {zone} but in {obj.Zone}", $"{obj.Card.Name} #{id.Value} in {player.Id}'s {zone}, owned by {obj.Owner}");
                }
        foreach (var obj in state.Objects.Values)
        {
            if (listed.Contains(obj.Zone) && !seen.Contains(obj.Id))
                yield return ($"in {obj.Zone} but not listed", $"{obj.Card.Name} #{obj.Id.Value}");
            // 704.5d: a token that has left the battlefield ceases to exist as the state-based actions are checked.
            if (atPriority && obj.IsToken && obj.Zone is not (Zone.Battlefield or Zone.Stack))
                yield return ($"at priority: token in {obj.Zone}", $"{obj.Card.Name} #{obj.Id.Value}");
            if (obj.Zone == Zone.Battlefield && !obj.PhasedOut)
            {
                // (An aura that enchants a card in a graveyard, Animate Dead, is on it until its trigger returns it.)
                if (obj.AttachedTo is { } host && state.Object(host) is not { Zone: Zone.Battlefield } && !(state.Object(host) is { Zone: Zone.Graveyard } && Characteristics.Of(state, obj).Subtypes.Contains("Aura")))
                    yield return ("attached to something not on the battlefield", $"{obj.Card.Name} #{obj.Id.Value} on #{host.Value}");
                if (atPriority && Characteristics.Of(state, obj) is { IsCreature: true, Toughness: <= 0 } creature)
                    yield return ("at priority: creature with 0 or less toughness", $"{obj.Card.Name} #{obj.Id.Value} ({creature.Power}/{creature.Toughness})");
                if (obj.Counters?.Any(x => x.Value < 0) == true)
                    yield return ("negative counters", $"{obj.Card.Name} #{obj.Id.Value}");
            }
        }
    }

    /// <summary>Where the game's log, applied in order to its first state, leaves a state other than the one it ended in; null where it doesn't.</summary>
    /// <param name="found">Told each kind of inconsistency the state has as a player gets priority (state-based actions done, 704.3), once a game.</param>
    internal static string Replayed(Game game, Action<string, string> found = null)
    {
        var state = game.Initial;
        HashSet<string> seen = [];
        for (var i = 0; i < game.Log.Count; i++)
        {
            state = Reducer.Apply(state, game.Log[i]);
            if (found is not null && game.Log[i] is PriorityGiven && !state.Over)
                foreach (var (kind, example) in Inconsistencies(state, atPriority: true))
                    if (seen.Add(kind))
                        found("at priority: " + kind, $"event {i}, turn {state.Turn} {state.Step}: {example}");
        }
        var (replayed, ended) = (new List<string>(), new List<string>());
        Canon(state, "", replayed, 0);
        Canon(game.State, "", ended, 0);
        for (var i = 0; i < Math.Max(replayed.Count, ended.Count); i++)
            if (replayed.ElementAtOrDefault(i) != ended.ElementAtOrDefault(i))
                return $"replayed {replayed.ElementAtOrDefault(i)} | ended {ended.ElementAtOrDefault(i)}";
        return null;
    }

    /// <summary>Where two games of the same seed part: the first event of a different kind, or the first line of their final states that differs.</summary>
    static string Differs(Game first, Game second)
    {
        for (var i = 0; i < Math.Max(first.Log.Count, second.Log.Count); i++)
            if (first.Log.ElementAtOrDefault(i)?.GetType() != second.Log.ElementAtOrDefault(i)?.GetType())
                return $"event {i}: {first.Log.ElementAtOrDefault(i)} | {second.Log.ElementAtOrDefault(i)}; before it: {first.Log.ElementAtOrDefault(i - 1)}";
        var (a, b) = (new List<string>(), new List<string>());
        Canon(first.State, "", a, 0);
        Canon(second.State, "", b, 0);
        for (var i = 0; i < Math.Max(a.Count, b.Count); i++)
            if (a.ElementAtOrDefault(i) != b.ElementAtOrDefault(i))
                return $"state: {a.ElementAtOrDefault(i)} | {b.ElementAtOrDefault(i)}";
        return null;
    }

    static readonly Dictionary<Type, System.Reflection.PropertyInfo[]> _recordProperties = [];

    /// <summary>A value as lines of path = value: a record by its declared properties, a collection by its items (a dictionary by key), a card by its name.</summary>
    static void Canon(object value, string path, List<string> lines, int depth)
    {
        switch (value)
        {
            case null:
                lines.Add($"{path} = null");
                return;
            case CardDefinition card:
                lines.Add($"{path} = card {card.Name}");
                return;
            case string or ValueType when value.GetType() is { IsPrimitive: true } or { IsEnum: true } || value is string or decimal:
                lines.Add($"{path} = {value}");
                return;
        }
        if (depth > 8)
        {
            lines.Add($"{path} = {value}");
            return;
        }
        // An ImmutableArray never set throws as it's enumerated: it reads as none.
        if (value.GetType() is { IsValueType: true, IsGenericType: true } array && array.GetGenericTypeDefinition() == typeof(ImmutableArray<>) && (bool)array.GetProperty("IsDefault")!.GetValue(value)!)
        {
            lines.Add($"{path} = default");
            return;
        }
        if (value is System.Collections.IDictionary dictionary)
        {
            var entries = new List<(string Key, object Value)>();
            foreach (System.Collections.DictionaryEntry entry in dictionary)
                entries.Add((entry.Key?.ToString() ?? "null", entry.Value));
            foreach (var (key, item) in entries.OrderBy(x => x.Key, StringComparer.Ordinal))
                Canon(item, $"{path}[{key}]", lines, depth + 1);
            return;
        }
        if (value is System.Collections.IEnumerable items)
        {
            var i = 0;
            var all = items.Cast<object>().ToList();
            // A set has no order of its own.
            if (value.GetType().Name.Contains("HashSet"))
                all = all.OrderBy(x => x?.ToString(), StringComparer.Ordinal).ToList();
            foreach (var item in all)
                Canon(item, $"{path}[{i++}]", lines, depth + 1);
            lines.Add($"{path}.Count = {i}");
            return;
        }
        var type = value.GetType();
        if (type.GetMethod("<Clone>$") is null && !type.IsValueType)
        {
            lines.Add($"{path} = {value}");
            return;
        }
        if (!_recordProperties.TryGetValue(type, out var properties))
        {
            var constructor = type.GetConstructors().OrderByDescending(x => x.GetParameters().Length).FirstOrDefault();
            var names = constructor?.GetParameters().Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
            properties = _recordProperties[type] = type.GetProperties().Where(x => names.Contains(x.Name) && x.GetIndexParameters().Length == 0).ToArray();
        }
        if (properties.Length == 0)
        {
            lines.Add($"{path} = {value}");
            return;
        }
        foreach (var property in properties)
            Canon(property.GetValue(value), $"{path}.{property.Name}", lines, depth + 1);
    }

    /// <param name="format">A folder under <c>decks/</c> (premodern, pauper): each game two of its playable tournament decks of
    /// different archetypes, rather than random corpus cards.</param>
    public static void Run(string rulesPath, int games, int seed, string format = null)
    {
        var cards = File.ReadLines(rulesPath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(IrJson.Deserialize<CardRules>)
            .Where(card => card.AllLines.All(line => line.EngineClosed && !line.Abilities.SelectMany(InterpreterSupport.Unsupported).Any()))
            .Select(CardDefinition.From)
            .Where(x => !x.IsLand && x.Types.Count > 0)
            .ToList();
        Console.WriteLine($"{cards.Count:N0} executable nonland cards");

        var lands = new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }
            .Select(name => new CardDefinition(name, ManaCost.Free, ["Basic"], ["Land"], [name], null, null, null, [], [], []))
            .ToList();
        var failures = new Dictionary<string, (int Count, int Seed, string Message, string Cards)>();
        var skips = new Dictionary<string, int>();
        // Each spell or ability by what it is: how often it resolved, and how often that changed nothing.
        var resolutions = new Dictionary<string, (int Resolved, int Idle)>();
        // What a finished game's state got wrong (a card listed in a zone it isn't in, an aura attached to nothing), with a seed.
        var broken = new Dictionary<string, (int Count, int Seed, string Example)>();
        var finished = 0;
        var turns = 0;
        var tournament = format is null ? null : NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).ToList();
        if (tournament is not null)
            Console.WriteLine($"{tournament.Count} playable {format} decks in {tournament.Select(x => x.Archetype).Distinct().Count()} archetypes");

        for (var g = 0; g < games; g++)
        {
            var gameSeed = seed + g;
            var rng = new Random(gameSeed);
            Deck Build(string name)
            {
                var colors = lands.OrderBy(_ => rng.Next()).Take(2).ToList();
                List<CardDefinition> deck = [];
                for (var i = 0; i < 24; i++)
                    deck.Add(cards[rng.Next(cards.Count)]);
                for (var i = 0; i < 16; i++)
                    deck.Add(colors[i % 2]);
                return new Deck(name, deck.ToImmutableList());
            }
            var decks = new[] { Build("A"), Build("B") };
            if (tournament is { Count: > 1 })
            {
                var first = tournament[rng.Next(tournament.Count)];
                var others = tournament.Where(x => x.Archetype != first.Archetype).ToList();
                var second = others.Count > 0 ? others[rng.Next(others.Count)] : tournament[rng.Next(tournament.Count)];
                decks = [first.Deck, second.Deck];
                if (Environment.GetEnvironmentVariable("SIMULATE_DECKS") is { Length: > 0 })
                    Console.WriteLine($"seed {gameSeed}: {first.Name} vs {second.Name}");
            }
            var game = Game.Start(decks, [new RandomAgent(gameSeed), new RandomAgent(gameSeed + 7919)], gameSeed);
            // SIMULATE_DECKS prints each game's decks; SIMULATE_TIMEOUT=<seconds> dumps a game that hasn't ended by then (an engine loop that emits nothing) and stops.
            if (Environment.GetEnvironmentVariable("SIMULATE_DECKS") is { Length: > 0 })
                Console.WriteLine($"seed {gameSeed}: A = {string.Join(", ", decks[0].Cards.Select(x => x.Name).Where(x => !lands.Any(l => l.Name == x)))}; B = {string.Join(", ", decks[1].Cards.Select(x => x.Name).Where(x => !lands.Any(l => l.Name == x)))}");
            var timeout = int.TryParse(Environment.GetEnvironmentVariable("SIMULATE_TIMEOUT"), out var seconds) ? seconds : 0;
            void Dump(string why)
            {
                if (Environment.GetEnvironmentVariable("SIMULATE_DUMP") is not { Length: > 0 } dumpDir)
                    return;
                Directory.CreateDirectory(dumpDir);
                var names = game.State.Objects.ToDictionary(x => x.Key, x => $"{x.Value.Card.Name} ({x.Value.Zone}, controller {x.Value.Controller}, attached to {x.Value.AttachedTo})");
                File.WriteAllLines(Path.Combine(dumpDir, $"game-{gameSeed}-{why}.log"),
                    names.Select(x => $"#{x.Key.Value} = {x.Value}").Concat(game.Log.TakeLast(400).Select(x => x.ToString())));
            }
            try
            {
                if (timeout > 0)
                {
                    var run = Task.Run(() => game.Run(maxTurns: 25));
                    if (!run.Wait(TimeSpan.FromSeconds(timeout)))
                    {
                        Dump("hang");
                        Console.WriteLine($"seed {gameSeed}: not over after {timeout}s at turn {game.State.Turn}, {game.Log.Count:N0} events; last: {string.Join(" | ", game.Log.TakeLast(5).Select(x => x.ToString()))}");
                        Environment.Exit(3);
                    }
                    run.GetAwaiter().GetResult();
                }
                else
                    game.Run(maxTurns: 25);
                finished++;
                turns += game.State.Turn;
            }
            catch (Exception thrown)
            {
                // The timed run wraps what the game threw.
                var ex = thrown is AggregateException { InnerException: { } inner } ? inner : thrown;
                var frame = ex.StackTrace?.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Contains("MTGEngine")) ?? "?";
                var key = $"{ex.GetType().Name} {frame}";
                var involved = string.Join(", ", game.State.Objects.Values.Where(x => x.Zone is Zone.Stack or Zone.Battlefield && !x.Card.IsLand).Select(x => x.Card.Name).Distinct().Take(8));
                failures[key] = failures.TryGetValue(key, out var seen) ? (seen.Count + 1, seen.Seed, seen.Message, seen.Cards) : (1, gameSeed, ex.Message, involved);
                // The failing game's events, with each object's card, for reading what went wrong.
                Dump("threw");
            }
            // SIMULATE_TRACE=<text>: the log around each resolution of a spell or ability whose description has the text.
            if (Environment.GetEnvironmentVariable("SIMULATE_TRACE") is { Length: > 0 } traced)
            {
                var described = new Dictionary<int, string>();
                for (var i = 0; i < game.Log.Count; i++)
                    switch (game.Log[i])
                    {
                        case SpellCast { Item: var item }: described[item.Id] = item.Description; break;
                        case AbilityActivated { Item: var item }: described[item.Id] = item.Description; break;
                        case Triggered { Item: var item }: described[item.Id] = item.Description; break;
                        case ResolutionBegan began when described.GetValueOrDefault(began.StackId, "").Contains(traced):
                            var end = game.Log.Skip(i).Select((x, k) => (x, k)).FirstOrDefault(p => p.x is Resolved).k + i;
                            Console.WriteLine($"seed {gameSeed}, turn {game.State.Turn}:");
                            foreach (var evt in game.Log.Skip(Math.Max(0, i - 12)).Take(end - Math.Max(0, i - 12) + 1))
                                Console.WriteLine("   " + evt.ToString()[..Math.Min(200, evt.ToString().Length)]);
                            break;
                    }
            }
            // SIMULATE_AROUND=<event>: the log leading up to that event, as an inconsistency names it, with each object's card.
            if (int.TryParse(Environment.GetEnvironmentVariable("SIMULATE_AROUND"), out var around))
            {
                var width = int.TryParse(Environment.GetEnvironmentVariable("SIMULATE_AROUND_WIDTH"), out var w) ? w : 40;
                Console.WriteLine($"seed {gameSeed}, events {Math.Max(0, around - width)} to {around}:");
                for (var i = Math.Max(0, around - width); i <= Math.Min(around, game.Log.Count - 1); i++)
                {
                    var text = game.Log[i].ToString();
                    text = System.Text.RegularExpressions.Regex.Replace(text, @"Object = #(\d+)", m => $"Object = #{m.Groups[1].Value} {game.State.Object(new ObjectId(int.Parse(m.Groups[1].Value)))?.Card.Name}");
                    Console.WriteLine($"   {i} {text[..Math.Min(230, text.Length)]}");
                }
                var then = game.Initial;
                foreach (var evt in game.Log.Take(around + 1))
                    then = Reducer.Apply(then, evt);
                foreach (var player in then.Players)
                    Console.WriteLine($"   {player.Id} at {player.Life}: {string.Join(", ", then.Battlefield.Where(x => x.Controller == player.Id).Select(x => $"{x.Card.Name} #{x.Id.Value}"))}");
            }
            // SIMULATE_TWICE=1: the same decks, agents and seed play the same game again, event for event.
            if (Environment.GetEnvironmentVariable("SIMULATE_TWICE") is { Length: > 0 } && game.State.Over)
            {
                var again = Game.Start(decks, [new RandomAgent(gameSeed), new RandomAgent(gameSeed + 7919)], gameSeed);
                try { again.Run(maxTurns: 25); } catch (Exception) { }
                if (Differs(game, again) is { } apart)
                    broken["the same seed played differently"] = broken.TryGetValue("the same seed played differently", out var had2) ? (had2.Count + 1, had2.Seed, had2.Example) : (1, gameSeed, apart);
            }
            // The log applied in order to the state the game started from is the state it ended in.
            if (Replayed(game, (kind, example) => broken[kind] = broken.TryGetValue(kind, out var met) ? (met.Count + 1, met.Seed, met.Example) : (1, gameSeed, example)) is { } diverged)
                broken["log doesn't replay to the state"] = broken.TryGetValue("log doesn't replay to the state", out var was) ? (was.Count + 1, was.Seed, was.Example) : (1, gameSeed, diverged);
            foreach (var (kind, example) in Inconsistencies(game.State))
                broken[kind] = broken.TryGetValue(kind, out var had) ? (had.Count + 1, had.Seed, had.Example) : (1, gameSeed, example);
            // Each skip with the stack item resolving when it happened.
            var items = new Dictionary<int, string>();
            var resolving = "";
            var changed = false;
            foreach (var evt in game.Log)
                switch (evt)
                {
                    case SpellCast { Item: var item }: items[item.Id] = item.Description; break;
                    case AbilityActivated { Item: var item }: items[item.Id] = item.Description; break;
                    case Triggered { Item: var item }: items[item.Id] = item.Description; break;
                    case ResolutionBegan began: resolving = items.GetValueOrDefault(began.StackId, ""); changed = false; break;
                    case Resolved:
                    {
                        var tally = resolutions.GetValueOrDefault(resolving);
                        resolutions[resolving] = (tally.Resolved + 1, tally.Idle + (changed ? 0 : 1));
                        resolving = "";
                        break;
                    }
                    case PriorityGiven or Passed or ModesChosen or MTGEngine.Core.ChoiceMade:
                        break;
                    case EffectSkipped skipped:
                    {
                        var key = $"{skipped.Kind}: {skipped.Why} ({resolving})";
                        skips[key] = skips.GetValueOrDefault(key) + 1;
                        break;
                    }
                    default:
                        changed = true;
                        break;
                }
        }

        Console.WriteLine($"{games:N0} games: {finished:N0} played through ({(finished == 0 ? 0 : turns / finished)} turns on average), {games - finished:N0} threw");
        foreach (var (key, (count, failedSeed, message, involved)) in failures.OrderByDescending(x => x.Value.Count))
            Console.WriteLine($"{count,6}x  {key}\n         seed {failedSeed}: {message}\n         in play: {involved}");
        Console.WriteLine("Inconsistent at the end of a game (games, first seed, example):");
        foreach (var (kind, (count, firstSeed, example)) in broken.OrderByDescending(x => x.Value.Count))
            Console.WriteLine($"{count,8}  {kind}  seed {firstSeed}: {example}");
        Console.WriteLine("Skipped at run time (kind: why), most often first:");
        foreach (var (kind, count) in skips.OrderByDescending(x => x.Value).Take(40))
            Console.WriteLine($"{count,8}  {kind}");
        // A spell or ability that did nothing every time it resolved, three times or more: worth a look (its condition never held,
        // or it reads something wrong).
        Console.WriteLine("Resolved three or more times and never changed anything (times):");
        foreach (var (what, (resolved, _)) in resolutions.Where(x => x.Key != "" && x.Value.Resolved >= 3 && x.Value.Idle == x.Value.Resolved).OrderByDescending(x => x.Value.Resolved).Take(150))
            Console.WriteLine($"{resolved,8}  {what}");
    }
}
