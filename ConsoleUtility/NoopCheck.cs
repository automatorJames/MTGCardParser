using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using MTGEngine.Core;

namespace ConsoleUtility;

/// <summary>
/// <c>noopcheck rules.jsonl [decks=dsk] [games=200] [seed=1] [maxturns=60] [parallel=8] [show=60] [trace=N]</c>: what an agent in training would
/// trip over. Agents that take any legal choice at random play the decks of <c>decks/&lt;format&gt;</c> against each other, and what the
/// game offered is held to its word: an action taken does what it says (the spell is cast, the ability is activated, the door opens),
/// an answer among those listed is kept, a choice has something to choose. An action that changed nothing and is offered again in the
/// same state is one an agent can take forever. Exceptions, games past the turn limit and what the engine skipped are listed too.
/// Each distinct finding once, with how often it came up and the first seed and turn (the same seed plays the same game; <c>trace=N</c>
/// with <c>games=1</c> prints the last N events at each finding).
/// </summary>
static partial class NoopCheck
{
    sealed record Finding(string Kind, string What);

    public static void Run(string rulesPath, IEnumerable<string> arguments)
    {
        var options = arguments.Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Number(string name, int fallback) => int.TryParse(options.GetValueOrDefault(name), out var value) ? value : fallback;
        var (format, games, seed, maxTurns) = (options.GetValueOrDefault("decks", "dsk"), Number("games", 200), Number("seed", 1), Number("maxturns", 60));
        var decks = LoadDecks(rulesPath, format);
        Console.WriteLine($"{decks.Count} playable {format} decks");
        if (decks.Count == 0)
            return;

        var found = new ConcurrentDictionary<Finding, (int Count, int Seed, string Where)>();
        var (actions, turns, over) = (0, 0, 0);
        var clock = Stopwatch.StartNew();
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Number("parallel", 8), 1, 8) }, g =>
        {
            var gameSeed = seed + g;
            var rng = new Random(gameSeed);
            var (first, second) = (rng.Next(decks.Count), decks.Count > 1 ? 1 + rng.Next(decks.Count - 1) : 0);
            NetDeck[] pair = [decks[first], decks[(first + second) % decks.Count]];
            Game game = null;
            var trace = games == 1 ? Number("trace", 0) : 0;
            var watch = new Watch((kind, what, where) => found.AddOrUpdate(new Finding(kind, what), (1, gameSeed, where),
                (_, had) => (had.Count + 1, Math.Min(had.Seed, gameSeed), gameSeed < had.Seed ? where : had.Where)))
            {
                Trace = trace == 0 ? null : what => Console.WriteLine($"--- {what}\n{string.Join("\n", game?.Log.TakeLast(trace).Select(x => "    " + Regex.Replace(x.ToString(), @"#(\d+)\b", m => $"{game.State.Object(new ObjectId(int.Parse(m.Groups[1].Value)))?.Card.Name}#{m.Groups[1].Value}")) ?? [])}"),
            };
            try
            {
                game = Game.Start([pair[0].Deck, pair[1].Deck], [new Any(gameSeed, watch), new Any(gameSeed + 7919, watch)], gameSeed);
                game.Run(maxTurns);
            }
            catch (Exception ex)
            {
                var frame = ex.StackTrace?.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x.Contains("MTGEngine")) ?? "?";
                watch.Report("exception", $"{ex.GetType().Name}: {ex.Message.Split('\n')[0]} {Regex.Replace(frame, @" in .*[\\/]", " in ")}", $"turn {game?.State.Turn}, last: {watch.Last}");
            }
            if (game is null)
                return;
            if (game.State.Turn >= maxTurns && !game.State.Players.Any(x => x.Lost))
                watch.Report("not over", $"after {maxTurns} turns", $"{pair[0].Name} v {pair[1].Name}, life {string.Join("-", game.State.Players.Select(x => x.Life))}");
            else
                Interlocked.Increment(ref over);
            foreach (var skipped in game.Skips)
                watch.Report("skipped", skipped.Key, game.Log.OfType<EffectSkipped>().FirstOrDefault()?.ToString());
            Interlocked.Add(ref actions, watch.Actions);
            Interlocked.Add(ref turns, game.State.Turn);
        });

        Console.WriteLine($"{games} games ({over} over), {turns:N0} turns, {actions:N0} actions other than passing, {clock.Elapsed.TotalSeconds:F0}s; {found.Count} distinct findings");
        foreach (var kind in found.GroupBy(x => x.Key.Kind).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            Console.WriteLine($"\n{kind.Key}: {kind.Count()} distinct, {kind.Sum(x => x.Value.Count):N0} times");
            foreach (var (finding, (count, at, where)) in kind.OrderByDescending(x => x.Value.Count).ThenBy(x => x.Key.What, StringComparer.Ordinal).Take(Number("show", 60)))
                Console.WriteLine($"  {count,5}x {finding.What}   [seed {at}, {where}]");
        }
        Environment.ExitCode = found.Keys.Any(x => x.Kind is not "skipped") ? 1 : 0;
    }

    /// <summary>The format's decks, reading only their own cards' rules.</summary>
    static List<NetDeck> LoadDecks(string rulesPath, string format)
    {
        static string Front(string name) => name.Split('/')[0].Trim().ToLowerInvariant();
        var names = Directory.EnumerateFiles(Path.Combine("decks", format), "*.txt", SearchOption.AllDirectories).SelectMany(File.ReadLines)
            .Select(x => x.Trim()).Where(x => x.Length > 0 && char.IsDigit(x[0]) && x.Contains(' ')).Select(x => Front(x[(x.IndexOf(' ') + 1)..])).ToHashSet();
        var own = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(own, File.ReadLines(rulesPath).Where(x => NameIn().Match(x) is { Success: true } match && names.Contains(Front(Regex.Unescape(match.Groups[1].Value)))));
            return NetDecks.Load(own, "decks").Where(x => x.Format == format && x.Playable).ToList();
        }
        finally { File.Delete(own); }
    }

    [GeneratedRegex(@"""Name""\s*:\s*""((?:[^""\\]|\\.)*)""")]
    private static partial Regex NameIn();

    /// <summary>What was taken and answered in one game, held against the events that followed.</summary>
    sealed class Watch(Action<string, string, string> report)
    {
        /// <summary>An action being judged: where it was taken, and the answers given to what it asked.</summary>
        (GameState Before, LegalAction Action, string Said, int LogFrom, PlayerId Player, List<(ChooseTargets Asked, ImmutableList<TargetRef> Given)> Answers)? _taken;

        (ChooseAttackers Asked, ImmutableList<(ObjectId Attacker, TargetRef Defender)> Given, int LogFrom)? _attacks;
        (ChooseBlockers Asked, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Given, int LogFrom)? _blocks;

        readonly HashSet<string> _idle = [];

        public int Actions { get; private set; }

        public string Last { get; private set; }

        string _where = "";

        public Action<string> Trace { get; init; }

        public void Report(string kind, string what, string where = null)
        {
            Trace?.Invoke($"{kind}: {what} ({where ?? _where})");
            report(kind, what, where ?? _where);
        }

        static string Named(GameState state, ObjectId id) => (state.Object(id) ?? state.LastKnownOf(id)) is { } obj ? obj.FaceDown ? $"face-down {obj.Card.Name}" : obj.Card.Name : "?";

        public static string Said(GameState state, LegalAction action) => action switch
        {
            PlayLand land => $"play {Named(state, land.Card)}",
            CastSpell cast => $"cast {Named(state, cast.Card)}{(cast.Free ? " free" : "")}{(cast.Alternative >= 0 ? $" (alternative {cast.Alternative})" : "")} from {state.Object(cast.Card)?.Zone}",
            ActivateAbility use => $"activate {Named(state, use.Source)}: {use.Text}",
            UnlockDoor door => $"unlock {Named(state, door.Room)} {(door.Back ? "second" : "first")} door",
            TurnFaceUp up => $"turn up {Named(state, up.Permanent)}",
            _ => action.GetType().Name,
        };

        /// <summary>As the game asks anything: what was taken before is judged by the events since.</summary>
        public void Asked(Game game, Decision decision)
        {
            var state = game.State;
            _where = $"turn {state.Turn} {state.Step}";
            Judge(game, decision as ChooseAction);
            Offered(state, decision);
        }

        void Judge(Game game, ChooseAction next)
        {
            if (_attacks is { } attacks && game.Log.Count > attacks.LogFrom)
            {
                var declared = game.Log.Skip(attacks.LogFrom).OfType<AttackersDeclared>().FirstOrDefault();
                if (declared is not null || next is not null)
                {
                    var made = declared?.Attackers ?? [];
                    // (A creature that can't attack alone, named alone though others could have joined it, stays home by its own rule.)
                    foreach (var (attacker, defender) in attacks.Given.Where(x => !(attacks.Given.Count == 1 && Alone(game.State, x.Attacker, "Attack"))).Where(x => !made.Contains(x.Attacker) || declared.Targets?.GetValueOrDefault(x.Attacker) is { } at && at != x.Defender))
                        Report("refused attack", Named(game.State, attacker) + (attacks.Given.Count == 1 ? " alone" : ""));
                    foreach (var extra in made.Where(x => !attacks.Given.Exists(y => y.Attacker == x) && !Compelled(game.State, x)))
                        Report("attack added", Named(game.State, extra));
                    _attacks = null;
                }
            }
            if (_blocks is { } blocks && game.Log.Count > blocks.LogFrom && game.Log.Skip(blocks.LogFrom).OfType<BlockersDeclared>().FirstOrDefault() is { } blocked)
            {
                foreach (var (blocker, attacker) in blocks.Given.Where(x => !blocked.Blocks.Contains((x.Blocker, x.Attacker))))
                    // (One creature isn't enough for an attacker with menace; which are together is the agent's to know.)
                    if (!(Characteristics.Of(game.State, game.State.Object(attacker) ?? game.State.LastKnownOf(attacker)).HasKeyword("Menace") && blocks.Given.Count(x => x.Attacker == attacker) == 1)
                        && !(Alone(game.State, blocker, "Block") && blocked.Blocks.Count == 0))
                        Report("refused block", $"{Named(game.State, blocker)} of {Named(game.State, attacker)}{(blocks.Given.Count == 1 ? " alone" : "")}");
                foreach (var (blocker, attacker) in blocked.Blocks.Where(x => !blocks.Given.Contains((x.Blocker, x.Attacker))))
                    Report("block added", $"{Named(game.State, blocker)} of {Named(game.State, attacker)}");
                _blocks = null;
            }

            if (next is null || _taken is not { } taken)
                return;
            _taken = null;
            var since = game.Log.Skip(taken.LogFrom).ToList();
            var did = taken.Action switch
            {
                PlayLand land => since.OfType<LandPlayed>().Any(x => x.Land == land.Card),
                // (Foretold, plotted, suspended: put into exile rather than cast.)
                CastSpell cast => since.Any(x => x is SpellCast { Item.Spell: { } spell } && spell == cast.Card || x is ZoneMoved { To: Zone.Exile } moved && moved.Object == cast.Card),
                ActivateAbility use => since.Any(x => x is AbilityActivated { Item.Source: var source } && source == use.Source || x is ManaAbilityActivated mana && mana.Source == use.Source),
                UnlockDoor door => since.OfType<DoorUnlocked>().Any(x => x.Room == door.Room && x.Back == door.Back),
                TurnFaceUp up => since.OfType<TurnedFace>().Any(x => x.Object == up.Permanent && !x.FaceDown),
                _ => since.Count > 0,
            };
            if (!did)
                Report("did nothing", taken.Said + (next.Player == taken.Player && next.Options.Contains(taken.Action) ? " — and offered again" : "")
                    + (Same(taken.Before, game.State) ? "" : " — with something else changed")
                    + (taken.Answers.Count > 0 ? $" after \"{Plain(taken.Answers[^1].Asked.Prompt)}\" ({taken.Answers[^1].Given.Count} of {taken.Answers[^1].Asked.Min}-{taken.Answers[^1].Asked.Max})" : ""));
            // The targets named are the item's, all of them.
            else if (since.Select(x => x is SpellCast cast ? cast.Item : x is AbilityActivated use ? use.Item : null).FirstOrDefault(x => x is not null) is { Targets: { } targets })
                foreach (var (asked, given) in taken.Answers.Where(x => x.Asked.Cancelable))
                    if (given.Any(x => !targets.Contains(x)))
                        Report("target dropped", $"{taken.Said}, \"{Plain(asked.Prompt)}\"");
        }

        /// <summary>A creature that must attack if able is added by its rule.</summary>
        static bool Compelled(GameState state, ObjectId id) =>
            (state.Object(id) ?? state.LastKnownOf(id)) is { } obj && (Characteristics.Of(state, obj) is var traits && (traits.Cant("MustAttack") || traits.Rules.Any(x => x.Cant?.StartsWith("MustAttack", StringComparison.Ordinal) == true))
                || state.LifeGainBanList.Any(x => x.Players.Contains(obj.Controller) && x.Action?.StartsWith("MustAttack", StringComparison.Ordinal) == true));

        static bool Alone(GameState state, ObjectId id, string verb) =>
            (state.Object(id) ?? state.LastKnownOf(id)) is { } obj && Characteristics.Of(state, obj).Rules.Any(x => x.Cant == verb && x.Modifiers?.Contains("Alone") == true);

        /// <summary>A choice with nothing to choose, or that no reader could make out.</summary>
        void Offered(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction action when action.Options.Distinct().Count() < action.Options.Count:
                    Report("offered twice", Said(state, action.Options.GroupBy(x => x).First(x => x.Count() > 1).Key));
                    break;
                case ChooseTargets targets when targets.Candidates.Count == 0 || targets.Min > targets.Candidates.Count || targets.Max < targets.Min || targets.Max == 0:
                    Report("nothing to choose", $"\"{Plain(targets.Prompt)}\" {targets.Min}-{targets.Max} of {targets.Candidates.Count}");
                    break;
                case ChooseTargets targets when targets.Candidates.Distinct().Count() < targets.Candidates.Count:
                    Report("candidate twice", $"\"{Plain(targets.Prompt)}\"");
                    break;
                case ChooseOne one when one.Options.Count < 2:
                    Report("nothing to choose", $"\"{Plain(one.Prompt)}\": {string.Join(" | ", one.Options)}");
                    break;
                // (Cards of one name among those to put in order are told apart by their place; one thing asked about twice isn't.)
                case ChooseOne one when one.Options.Distinct().Count() == 1 && one.TriggerEffects is null && !one.Prompt.StartsWith("Choose the card to put", StringComparison.Ordinal):
                    Report("options alike", $"\"{Plain(one.Prompt)}\": {string.Join(" | ", one.Options)}");
                    break;
                case ChooseNumber number when number.Max <= number.Min:
                    Report("nothing to choose", $"\"{Plain(number.Prompt)}\" {number.Min}-{number.Max}");
                    break;
                case ChooseAttackers { LegalAttacks.Count: 0 }:
                    Report("nothing to choose", "attackers");
                    break;
            }
            // A node's or a type's name where words should be ("ChangeZone").
            foreach (var text in (decision is ChooseOne { AnyName: null, TriggerEffects: null } said ? said.Options.Prepend(said.Prompt) : [decision.Prompt]).Concat(decision is ChooseAction { Options: var all } ? all.OfType<ActivateAbility>().Select(x => x.Text ?? "") : []))
                if (NodeName().IsMatch(text))
                    Report("not in words", $"\"{Plain(text)}\"" + (decision is ChooseOne { Options: var among } ? $" among {string.Join(" | ", among.Select(Plain))}" : ""));
        }

        public void Took(Game game, PlayerId player, LegalAction action)
        {
            Last = Said(game.State, action);
            if (action is PassPriority)
                return;
            Actions++;
            // The same action from the same position on the same turn: nothing came of it the time before.
            if (game.State.StackIsEmpty && !_idle.Add($"{Print(game.State)}{player.Value}{action}"))
                Report("goes nowhere", $"{Last}: taken twice from the same position");
            _taken = (game.State, action, Last, game.Log.Count, player, []);
        }

        public void Answered(Game game, Decision decision, DecisionResponse response)
        {
            // ("Creatures can't attack you unless their controller pays {2}": asked, and it may not have been paid.)
            if (decision is YesNo)
                _attacks = null;
            switch (decision)
            {
                case ChooseTargets targets: _taken?.Answers.Add((targets, response.Targets ?? [])); break;
                case ChooseAttackers attackers: _attacks = (attackers, response.Attacks ?? [], game.Log.Count); break;
                case ChooseBlockers blockers: _blocks = (blockers, response.Blocks ?? [], game.Log.Count); break;
            }
        }

        static bool Same(GameState one, GameState other) => ReferenceEquals(one, other) || Print(one) == Print(other);

        /// <summary>A position in short: whose turn and step, each player's totals and zones, and each permanent as it is.</summary>
        static string Print(GameState state)
        {
            var print = new StringBuilder($"{state.Turn} {state.Step} {state.Stack.Count} {state.Temporary.Count} {state.DelayedTriggers.Count};");
            foreach (var player in state.Players)
                print.Append($"{player.Life} {player.Pool.Total} {player.LandsPlayedThisTurn} {player.Energy} {player.Poison} h{string.Join(",", player.Hand.Select(x => x.Value))} l{player.Library.Count} g{string.Join(",", player.Graveyard.Select(x => x.Value))} e{player.ZoneList(Zone.Exile).Count};");
            foreach (var it in state.Battlefield)
            {
                var traits = Characteristics.Of(state, it);
                print.Append($"{it.Id.Value} {it.ZoneChangeCount} {it.Controller.Value} {it.Tapped} {it.FaceDown} {it.Transformed} {it.Damage} {it.AttachedTo?.Value} {traits.Power}/{traits.Toughness} {traits.Keywords.Count} {traits.Abilities.Count}")
                    .Append(string.Join(",", (it.Counters ?? ImmutableDictionary<string, int>.Empty).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}{x.Value}")))
                    .Append(string.Join(",", (it.Choices ?? ImmutableDictionary<string, string>.Empty).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}={x.Value}"))).Append(';');
            }
            return print.ToString();
        }

        static string Plain(string text) => Regex.Replace(text ?? "", @"#\d+|\d+", "N");
    }

    [GeneratedRegex(@"\b[A-Z][a-z]+(?:[A-Z][a-z]+)+\b|MTGRules|\bnothing\b|^$")]
    private static partial Regex NodeName();

    /// <summary>Takes any legal choice, all alike: what a policy at the start of its training does. Passing gets its share, so turns end.</summary>
    sealed class Any(int seed, Watch watch) : IGameDecisionMaker
    {
        readonly Random _rng = new(seed);
        readonly Dictionary<(int Turn, ObjectId Source, int Index), int> _used = [];

        public DecisionResponse Decide(GameState state, Decision decision) => new();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            watch.Asked(game, decision);
            var response = Pick(game.State, decision);
            if (decision is ChooseAction action)
                watch.Took(game, action.Player, action.Options[response.Index]);
            else
                watch.Answered(game, decision, response);
            return response;
        }

        DecisionResponse Pick(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction action:
                {
                    // (A free ability can be used all turn long: a few times are enough.)
                    var open = Enumerable.Range(0, action.Options.Count).Where(i => action.Options[i] is not (PassPriority or TapForMana or UndoManaTap)
                        && !(action.Options[i] is ActivateAbility use && _used.GetValueOrDefault((state.Turn, use.Source, use.Index)) >= 4)).ToList();
                    var pass = action.Options.FindIndex(x => x is PassPriority);
                    if (open.Count == 0 || pass >= 0 && _rng.NextDouble() < 0.25)
                        return DecisionResponse.Choose(Math.Max(0, pass));
                    var pick = open[_rng.Next(open.Count)];
                    if (action.Options[pick] is ActivateAbility taken)
                        _used[(state.Turn, taken.Source, taken.Index)] = _used.GetValueOrDefault((state.Turn, taken.Source, taken.Index)) + 1;
                    return DecisionResponse.Choose(pick);
                }
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.OrderBy(_ => _rng.Next()).Take(_rng.Next(Math.Min(targets.Min, targets.Max), targets.Max + 1)).ToList());
                case ChooseAttackers attackers:
                    return new DecisionResponse(Attacks: [.. (attackers.LegalAttacks ?? []).GroupBy(x => x.Attacker).Where(_ => _rng.NextDouble() < 0.6).Select(x => x.ElementAt(_rng.Next(x.Count())))]);
                case ChooseBlockers blockers:
                    return new DecisionResponse(Blocks: [.. blockers.LegalBlocks.GroupBy(x => x.Blocker).Where(_ => _rng.NextDouble() < 0.6).Select(x => x.ElementAt(_rng.Next(x.Count())))]);
                case YesNo asked:
                    return new DecisionResponse(Yes: asked.Prompt.StartsWith(Game.KeepPrompt) || _rng.NextDouble() < 0.6);
                case ChooseOne one:
                    return DecisionResponse.Choose(_rng.Next(Math.Max(1, one.Options.Count)));
                case ChooseNumber number:
                    return new DecisionResponse(Number: _rng.Next(number.Min, Math.Max(number.Min, number.Max) + 1));
                case DivideDamage divide:
                {
                    // Each point to any of them.
                    var amounts = new int[divide.Among.Count];
                    for (var i = 0; i < divide.Total; i++)
                        amounts[_rng.Next(amounts.Length)]++;
                    return new DecisionResponse(Amounts: [.. amounts]);
                }
                default:
                    return new DecisionResponse();
            }
        }
    }
}
