using System.Diagnostics;
using System.Text.Json;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGEngine.Core;
using Told = (int Action, System.Collections.Immutable.ImmutableHashSet<MTGEngine.Core.ObjectId> Attackers, System.Collections.Immutable.ImmutableList<(MTGEngine.Core.ObjectId Blocker, MTGEngine.Core.ObjectId Attacker)> Blocks,
    System.Collections.Immutable.ImmutableList<MTGEngine.Core.TargetRef> Targets, int? Mode, string ModeText, (int At, string Prompt, MTGEngine.Core.DecisionResponse Response)? Answer);

namespace ConsoleUtility;

/// <summary>
/// <c>arena rules.jsonl [a=search] [b=random] [pairs=20] [seed=1] [rollouts=24] [horizon=1] [combat=1] [maxturns=40] [coherent=1] [parallel=cores/4] [workers=0] [record=games.jsonl.gz] [explore=0] [why="what the run is meant to show"]</c>:
/// agent A against agent B over random corpus deck pairs. Each pair is played twice, each agent taking each deck once
/// and each seat once, so neither a better deck nor going first favours either side. Agents:
/// <list type="bullet">
/// <item><c>random</c>: <see cref="RandomAgent"/>.</item>
/// <item><c>heuristic</c>: <see cref="HeuristicAgent"/>.</item>
/// <item><c>search</c>: <see cref="SearchAgent"/> with heuristic rollouts and a heuristic fallback.</item>
/// <item><c>search-random</c>: <see cref="SearchAgent"/> with random rollouts and a random fallback.</item>
/// <item><c>tree</c>: <see cref="TreeSearchAgent"/> with heuristic rollouts and fallback (<c>iterations</c>, <c>explore</c>; the rollout budget by default).</item>
/// </list>
/// An agent can carry settings of its own, overriding the arena-wide ones: <c>search,eval=fit.json,rollouts=96,horizon=2</c>
/// (<c>eval</c>: weights saved by evalcheck; <c>targets</c>, <c>candidates</c>, <c>combat</c>, <c>prune</c>, <c>prior</c>, <c>keystops</c>; <c>fetch=0</c>: the heuristic agent ignores what a fetch land finds; <c>animate=0</c>: it animates creature lands only at random; <c>ramp=0</c>: it never activates a mana ability payment doesn't use (Lotus Petal, Gaea's Cradle); <c>reanimate=0</c>: it casts Exhume with nothing to return; <c>read=0</c>: the search knows the opponent's decklist, a cheat (by default it guesses their deck from the format's playable lists and the cards it has seen; with no lists for the format, it knows it); <c>threads</c>: how many of a search's rollouts run at once (all the cores by default); <c>extra</c>: the heuristic
/// agent's chance of attacking with a creature its plan leaves out).
/// What a search may be given beside that, off by default: <c>leaf</c> (a second judge where a rollout ends, a model's file) and its share <c>leafweight</c> (0.5);
/// <c>policy</c> (a learned policy's file, or <c>long:64:2:0.04</c>, a stand-in: 64 rollouts a plan two turns on, with noise of 0.04), <c>policyweight</c> (the rollouts its word
/// counts for, 8), <c>policyjudge</c> (the learned judge whose word on what each plan leaves behind the policy was taught to hear), <c>policycut</c> (plans it puts that far below its best get no rollouts), <c>valueweight</c> (its value's share where a rollout ends), <c>policyrolls=1</c> (it plays the rollouts),
/// <c>leafat=1</c> (with horizon=2: those two judge the position after the next turn, the evaluation the one where the rollout ends), <c>rollouts=0</c> (it alone chooses); <c>lines=1</c> (before combat each play is judged with the best attack to follow it).
/// The duel service's bot is <c>search,holdtricks=1,holdinstants=1,restrain=1</c>. What it was taught from its own misplays, each on unless set
/// to 0: <c>savetricks</c>, <c>subsets</c>, <c>declare</c>, <c>moreblocks</c>, <c>patient</c>, <c>holdmana</c>, <c>doors</c>, <c>equiponce</c>, <c>careful</c>
/// <c>scaled</c>, <c>timely</c>, <c>unforced</c>, <c>thrift</c>, <c>gangs</c>, <c>fuller</c> (see <see cref="SearchOptions"/>), <c>discards</c> (what the heuristic
/// agent discards), <c>picks</c> (which card it puts into its hand), <c>equips</c> (off unless set to 1: it equips its best attacker with mana left over; in a search, the rollouts' player only), <c>held</c>, <c>exiled</c>, <c>reveals</c>, <c>partial</c>, <c>arriving</c> (off unless set to 1), <c>within</c> (choices on the way of a play weighed too), <c>opens</c>, <c>ambush</c> (off unless set to 1; the rollouts' player only), <c>kills</c> (off unless set to 1: the simple player attacks with everything when no blocks can stop the win, and first does what makes that so), <c>lurks</c>, <c>lends</c>, <c>midway</c>, <c>blocked</c>, <c>finishes</c>, <c>better</c> (of the opponent's creatures the better one where two score level), <c>lent</c> (a creature borrowed for the turn attacks too), <c>pumps</c> (a block its own pump wins), <c>heldauras</c> (off unless set to 1), <c>dwindling</c> (off unless set to 1), <c>hidden</c>, <c>doubled</c>, <c>unhurried</c>, <c>valued</c>, <c>through</c> (off unless set to 1), <c>dear</c>, <c>ganged</c> (off unless set to 1: the rollouts' opponent blocks with two), <c>twins</c>, <c>level</c>, <c>mirrors</c>, <c>spared</c> (which permanent is given up for a cost: see <see cref="GivingUp.Cost"/>), <c>pairs</c> (off unless set to 1: it blocks one attacker with two creatures, and attacks with that in mind; the simple bot won 48.4% of 4,000 games with it), <c>people</c> (off unless set to 1: the rollouts' player alone does, and takes even trades, as people do), <c>wards</c> (what a ward paid with a card takes off a target) <c>already</c> (a spell isn't taken for one that wins when the attack wins without it), <c>later</c> (a permanent that changes nothing about this turn's combat is cast after it), <c>trades</c> (a creature isn't attacked with into a blocker worth less that kills it unless that is clearly better), <c>safer</c> (which may be weighed
/// against an attack dropped early), <c>second</c> (off unless set to 1: a plan dropped early that stands above the winner is played on), <c>wiselands</c> (which land to play or
/// find: see <see cref="LandChoice"/>) <c>wisecosts</c> (what to give up for a cost, and whether to: see <see cref="GivingUp"/>)
/// and <c>pinned</c> (a creature Unable to Scream is on doesn't get another), <c>returns</c> (Cadaver Lab waits for a creature card in the graveyard), <c>gives</c> (no equip, aura or spell for what its target has already), <c>open</c> (a door is unlocked after combat), <c>used</c> (mana held for an instant the rollouts do cast is believed).
/// With <c>decks=premodern</c> (a folder under <c>decks/</c>), each pair is two playable tournament decks of different
/// archetypes. Otherwise decks are two-color and castable (<see cref="CorpusDecks.Coherent"/>) unless <c>coherent=0</c>. A game still going at
/// <c>maxturns</c> is drawn; the score counts a draw as half a win. With <c>stop=1</c> the arena stops starting games once
/// the deck pairs say which agent is better at 99% (pairs finished early are a little more likely to be quick games). <c>parallel</c> games are played at once on this
/// machine (half its cores by default: a game averages about a core, its rollouts' bursts use the rest). With <c>workers=1</c>, this machine and
/// each bot worker are boxes in one pool, taking batches from the same queue (see <see cref="ArenaWorkers"/>;
/// <c>parallel=0</c> leaves this machine out). Each game is seeded on its own, so the results are those of playing them
/// one by one, wherever they're played.
/// <para>
/// With <c>record=FILE</c>, every searched decision of both players is written to the file, a line of JSON each (<see cref="DecisionRecord"/>), a game's
/// lines together as it finishes; <c>FILE.gz</c> is packed. The same command again goes on where the file ends (<see cref="GameRecordFile"/>). Game n of the
/// seed's run is <c>seed-n</c>, and games 2p and 2p + 1 are the same decks and cards with the players changed about: keep them on one side of a split.
/// Pair p is dealt by seed + p: keep the seeds of runs further apart than their pairs. With <c>explore=0.1</c>, a player plays another of its better plans
/// at one searched decision in ten (<see cref="SearchOptions.Explore"/>; <c>explore</c> in an agent's own settings is for it alone), marked <c>explored</c>.
/// </para>
/// <para>
/// With <c>parted=40</c>, B's bot is asked at every choice of A's too, with the same deals and luck; where it would have done something else, both plays are
/// played to the end so many times on fresh deals by simple players, and <c>partedstrong=4</c> times by <c>strongbot=search,rollouts=8</c> (<see cref="PartedChoices"/>).
/// The games go as they do without it. <c>partedwith=SPEC;SPEC</c> asks those bots in B's place (<c>again</c>: A's own with other deals and luck, which tells
/// how often chance alone parts them), <c>partedat=BeginCombat</c> only at that step of A's own turns, <c>partedturns=3-7</c> only on those of its turns,
/// <c>partedwhere=offered</c> only where it is about to attack and has a creature two blockers together would kill for less (<c>rest</c>: everywhere else), <c>equipment</c> only with an equipment on the battlefield (<c>unequipped</c>: without), <c>modal</c> and <c>flow</c> only with a counterspell that has another mode, or an instant that draws, in its hand, and
/// several strong bots may be named too (<c>strongbot=SPEC;SPEC</c>), each playing <c>partedstrong</c> times. <c>only=0-7,12</c> plays only those games of the run.
/// </para>
/// <para>
/// An agent of another build: <c>b=search,…,build=C:/some/folder</c>, with that folder's <c>MTGEngine.Agents.dll</c> and this build's engine (<see cref="OtherBuild"/>), for a change no setting turns off.
/// The workers get the file too. With <c>swapped=1</c> and a and b named the other way round the same games are played, each pair's two in the other order. <c>record</c> and <c>parted</c> can't be had with it.
/// </para>
/// <para>
/// With <c>compare=FILE</c>, not a match: a plays both seats, one game a pair, and each choice b would answer otherwise is written to the file and played on (<see cref="ComparedChoices"/>,
/// with <c>votes</c>, <c>strong</c>, <c>strongbot</c>, <c>strongturns</c> and <c>share</c>). It goes on where the file ends; <c>compared FILE</c> says what is there so far.
/// b may be another build's; then <c>parts=FOLDER;FOLDER</c> names builds of a's code with one thing each taken out, and a choice that lasts is put down to each of them that answers it as b does.
/// Several judges (<c>strongbot=SPEC;SPEC</c>) play on from the same choices; <c>near=1</c> asks b only where a player faces a lethal attack.
/// </para>
/// </summary>
static class ArenaCommands
{
    /// <summary>The arena's own settings, those of an agent aside (which Configure asks for one by one: <see cref="AskedSettings"/>).</summary>
    static readonly string[] Known = ["a", "b", "pairs", "seed", "rollouts", "horizon", "combat", "explore", "maxturns", "mulligans", "decks", "deck", "coherent", "parallel", "workers", "fill", "games", "stop", "against", "record", "verbose", "why", "swapped", "parts", "near", "parted", "partedstrong", "partedwith", "partedat", "partedturns", "partedwhere", "strongbot", "only", "compare", "strong", "strongturns", "votes", "share"];

    /// <summary>An agent's settings, with which of them were asked for: one that never was is a name nobody knows.</summary>
    sealed class AskedSettings(IEnumerable<string> given)
    {
        readonly Dictionary<string, string> _all = given.Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x.ElementAtOrDefault(1) ?? "");
        readonly HashSet<string> _asked = [];

        public IEnumerable<string> Keys => _all.Keys;

        public IEnumerable<string> Unasked => Others?.Invoke() ?? _all.Keys.Where(x => !_asked.Contains(x));

        /// <summary>For an agent of another build (<see cref="OtherBuild"/>), which was told its settings: what it hasn't asked for.</summary>
        public Func<List<string>> Others { get; init; }

        public bool TryGetValue(string key, out string value)
        {
            _asked.Add(key);
            return _all.TryGetValue(key, out value);
        }

        public string GetValueOrDefault(string key) => TryGetValue(key, out var value) ? value : null;
    }

    /// <summary>
    /// What makes the agents of an arena with these settings, as <see cref="OtherBuild"/> asks it of its own copy of this code: from an agent's settings (without <c>build</c>), how to make one from a
    /// seed, what it plays with, and which of the settings nobody asked for once one was made.
    /// </summary>
    public static Func<string, (Func<int, IDecisionMaker> Create, Dictionary<string, object> Shown, Func<List<string>> Unasked)> Maker(string rulesPath, List<string> settings)
    {
        Func<string, (Func<int, IDecisionMaker>, Dictionary<string, object>, Func<List<string>>)> maker = null;
        Run(rulesPath, settings, x => maker = x);
        return maker;
    }

    /// <summary>What a searching agent counted; null for another.</summary>
    public static (int Searched, double Seconds, int Rollouts, int Failed)? Counted(IDecisionMaker agent) =>
        agent switch { SearchAgent s => s.Stats, TreeSearchAgent s => s.Stats, _ => (SearchStats)null } is { } stats ? (stats.Searched, stats.Seconds, stats.Rollouts, stats.FailedRollouts) : null;

    /// <summary>Tells a searching agent how many choices came before the next (<see cref="ComparedChoices.Bot"/>); null for another.</summary>
    public static Action<int> Counting(IDecisionMaker agent) => agent is SearchAgent s ? n => s.Stats.Decisions = n : null;

    /// <summary>The plan behind a searching agent's last answer, in the engine's types alone, for another build to read (<see cref="OtherBuild.Asked"/>).</summary>
    public static Told? LastPlan(IDecisionMaker agent) => agent is SearchAgent { LastPlan: { } x }
        ? (x.Action, x.Attackers, x.Blocks, x.Targets, x.Mode, x.ModeText, x.Answer is { } y ? (y.At, y.Prompt, y.Response) : null) : null;

    /// <summary>What compares a's choices with b's. (On its own, for a copy that makes the agents of a build without it: <see cref="OtherBuild"/>.)</summary>
    static ComparedChoices.Setup Comparing(Func<string, int, IDecisionMaker> make, string a, string b, List<string> settings, List<string> strong, int votes, int deals, int turns, double share, bool each, bool near)
    {
        ComparedChoices.Bot Asked(string spec, int s) => make(spec, s) is var made && made is SearchAgent own ? own
            : OtherBuild.Asked(made) ?? throw new ArgumentException($"compare asks two search bots, not {spec}");
        string With(IReadOnlyList<string> others) => string.Join(',', a.Split(',').Where(x => !others.Any(y => y.Split('=')[0] == x.Split('=')[0])).Concat(others));
        return new(s => make(a, s) as SearchAgent ?? throw new ArgumentException($"compare asks two search bots, not {a}"), s => Asked(b, s), (others, s) => Asked(With(others), s), s => make(strong[0], s),
            settings, votes, deals, turns, share, each, [.. strong.Skip(1).Select(x => (Func<int, IDecisionMaker>)(s => make(x, s)))], near);
    }

    /// <summary>The first line of a comparison's file. (On its own, as <see cref="Comparing"/> is: a build whose setup lacks one of these couldn't make its agents else.)</summary>
    static string Heading(ComparedChoices.Setup asked, string a, string b, int seed, string decks, string strongbot) =>
        JsonSerializer.Serialize(new { run = 1, a, b, seed, decks, votes = asked.Votes, strong = asked.Deals, strongturns = asked.Turns, share = asked.Share, near = asked.Near, strongbot });

    public static void Run(string rulesPath, IEnumerable<string> settings) => Run(rulesPath, settings, null);

    /// <param name="making">Given, no game is played: it's told what makes the agents (<see cref="Maker"/>).</param>
    static void Run(string rulesPath, IEnumerable<string> settings, Action<Func<string, (Func<int, IDecisionMaker>, Dictionary<string, object>, Func<List<string>>)>> making)
    {
        settings = settings.ToList();
        // (A name it doesn't know was passed over once: a misspelt setting, and the run measured something else.)
        if (settings.Where(x => !x.Contains('=') || !Known.Contains(x.Split('=')[0])).ToList() is { Count: > 0 } strange)
            throw new ArgumentException($"arena knows no {string.Join(", ", strange)}; it knows {string.Join(", ", Known)}");
        var options = settings.Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x[1]);
        string Text(string key, string fallback) => options.GetValueOrDefault(key, fallback);
        int Number(string key, int fallback) => int.TryParse(options.GetValueOrDefault(key), out var value) ? value : fallback;
        var (a, b) = (Text("a", "search"), Text("b", "random"));
        var pairs = Number("pairs", 20);
        var seed = Number("seed", 1);
        var maxTurns = Number("maxturns", 40);
        var search = new SearchOptions(Rollouts: Number("rollouts", 24), Horizon: Number("horizon", 1), Combat: Number("combat", 1) != 0);

        var arenaExplore = options.TryGetValue("explore", out var exploring) ? double.Parse(exploring, System.Globalization.CultureInfo.InvariantCulture) : 0;
        var evaluators = new Dictionary<string, BoardEvaluator>();
        var policies = new Dictionary<string, IPolicy>();
        // The decks a search guesses the opponent's from: the format's playable lists (none: it knows the opponent's).
        var deckModel = new Lazy<DeckModel>(() =>
            Text("decks", "") is { Length: > 0 } format && Directory.Exists("decks")
            && NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).Select(x => x.Deck).ToList() is { Count: > 0 } lists
                ? new DeckModel(lists)
                : null);
        var others = new Dictionary<string, Func<string, (Func<int, IDecisionMaker> Create, Dictionary<string, object> Shown, Func<List<string>> Unasked)>>();
        var arenaGiven = new[] { "rollouts", "horizon", "combat", "explore" }.Where(options.ContainsKey).ToList();
        // kind[,setting=value...]: settings override the arena-wide ones for this agent alone. Shown is what the agent
        // plays with, defaults included, for the run's record (RunLog).
        (Func<int, IDecisionMaker> Create, Dictionary<string, object> Shown, AskedSettings Own) Configure(string spec)
        {
            var parts = spec.Split(',');
            var kind = parts[0];
            var own = new AskedSettings(parts.Skip(1));
            // build=PATH: made by that build, with the same settings.
            if (own.TryGetValue("build", out var build))
            {
                if (making is not null)
                    throw new ArgumentException($"{spec}: a build within a build");
                var other = OtherBuild.At(build);
                Func<string, (Func<int, IDecisionMaker> Create, Dictionary<string, object> Shown, Func<List<string>> Unasked)> maker;
                lock (others)
                    maker = others.TryGetValue(build, out var known) ? known : others[build] = other.Maker(rulesPath, settings.ToList());
                var made = maker(string.Join(',', parts.Where(x => !x.StartsWith("build="))));
                made.Shown["build"] = $"{build} ({other.Version})";
                return (s => made.Create(s), made.Shown, new AskedSettings([]) { Others = made.Unasked });
            }
            double Real(string key, double fallback) => own.TryGetValue(key, out var v) ? double.Parse(v, System.Globalization.CultureInfo.InvariantCulture) : fallback;
            int Whole(string key, int fallback) => own.TryGetValue(key, out var v) ? int.Parse(v) : fallback;
            var (instants, abilities, extra, yes, worth) = (Real("instants", 0.25), Real("abilities", 0.08), Real("extra", 0.1), Real("yes", 1), Real("removalworth", 0));
            var (roles, lands, abilityRoles, mulligan) = (Whole("roles", 1) != 0, Whole("lands", 1) != 0, Whole("abilityroles", 1) != 0, Whole("mulligan", 1) != 0);
            var (fetch, animate, ramp, reanimate, tricks) = (Whole("fetch", 1) != 0, Whole("animate", 1) != 0, Whole("ramp", 1) != 0, Whole("reanimate", 1) != 0, Whole("tricks", 0) != 0);
            var (names, discard, scaling, mullColors) = (Whole("names", 1) != 0, Whole("discard", 1) != 0, Whole("scaling", 1) != 0, Whole("mullcolors", 0) != 0);
            var curve = Whole("curve", 0) != 0;
            // (Read here, not as a rollout's player is made, so that a bot given them isn't refused as not having them.)
            var (modes, flow, opens, ambush, kills) = (Whole("modes", 1) != 0, Whole("flow", 0) != 0, Whole("opens", 0) != 0, Whole("ambush", 0) != 0, Whole("kills", 0) != 0);
            HeuristicAgent Heuristic(int s) => new(s, instantChance: instants, abilityChance: abilities, extraAttackerChance: extra, castByRole: roles, yesChance: yes, chooseLands: lands, abilitiesByRole: abilityRoles, mulligan: mulligan, fetchLands: fetch, animateLands: animate, ramp: ramp, skipEmptyReanimation: reanimate, removalWorth: worth, combatTricks: tricks, nameCards: names, discardOutlets: discard, scalingLands: scaling, mulliganColors: mullColors, curve: curve, saveTricks: Whole("savetricks", 1) != 0, doors: Whole("doors", 1) != 0, wiseDiscards: Whole("discards", 1) != 0, pairs: Whole("pairs", 0) != 0 || Whole("people", 0) != 0, trades: Whole("people", 0) != 0, cardWards: Whole("wards", 1) != 0, picks: Whole("picks", 1) != 0, wiseLands: Whole("wiselands", 1) != 0, wiseCosts: Whole("wisecosts", 1) != 0, spared: Whole("spared", 1) != 0, equips: Whole("equips", 0) != 0, modes: modes, flow: flow, opens: opens, ambush: ambush, kills: kills);
            // The agent's own decisions, held back from what a sensible player wouldn't do (restrain=1, as the duel service's bot), not its rollouts'.
            HeuristicAgent Own(int s) => new(s, instantChance: instants, abilityChance: abilities, extraAttackerChance: extra, castByRole: roles, yesChance: yes, chooseLands: lands, abilitiesByRole: abilityRoles, mulligan: mulligan, fetchLands: fetch, animateLands: animate, ramp: ramp, skipEmptyReanimation: reanimate, removalWorth: worth, combatTricks: tricks, nameCards: names, discardOutlets: discard, scalingLands: scaling, mulliganColors: mullColors, curve: curve, restrain: Whole("restrain", 0) != 0, saveTricks: Whole("savetricks", 1) != 0, doors: Whole("doors", 1) != 0, wiseDiscards: Whole("discards", 1) != 0, pairs: Whole("pairs", 0) != 0, cardWards: Whole("wards", 1) != 0, picks: Whole("picks", 1) != 0, wiseLands: Whole("wiselands", 1) != 0, wiseCosts: Whole("wisecosts", 1) != 0, spared: Whole("spared", 1) != 0, kills: kills);
            var searching = kind is "search" or "search-random" or "tree";
            var options = !searching ? null : search with
            {
                Rollouts = Whole("rollouts", search.Rollouts),
                Horizon = Whole("horizon", search.Horizon),
                Combat = Whole("combat", search.Combat ? 1 : 0) != 0,
                TargetOptions = Whole("targets", search.TargetOptions),
                MaxCandidates = Whole("candidates", search.MaxCandidates),
                Prune = Whole("prune", search.Prune ? 1 : 0) != 0,
                PriorMargin = Real("prior", search.PriorMargin),
                KeyStops = Whole("keystops", search.KeyStops ? 1 : 0) != 0,
                PastSkips = Whole("skips", search.PastSkips ? 1 : 0) != 0,
                HoldTricks = Whole("holdtricks", search.HoldTricks ? 1 : 0) != 0,
                KeepPrior = Whole("keepprior", search.KeepPrior ? 1 : 0) != 0,
                SaveTricks = Whole("savetricks", 1) != 0,
                HoldInstants = Whole("holdinstants", search.HoldInstants ? 1 : 0) != 0,
                Subsets = Whole("subsets", 1) != 0,
                Declare = Whole("declare", 1) != 0,
                MoreBlocks = Whole("moreblocks", 1) != 0,
                Patient = Whole("patient", 1) != 0,
                HoldMana = Whole("holdmana", 1) != 0,
                Doors = Whole("doors", 1) != 0,
                EquipOnce = Whole("equiponce", 1) != 0,
                Careful = Whole("careful", 1) != 0,
                Scaled = Whole("scaled", 1) != 0,
                Timely = Whole("timely", 1) != 0,
                Unforced = Whole("unforced", 1) != 0,
                Thrift = Whole("thrift", 1) != 0,
                Gangs = Whole("gangs", 1) != 0, Clean = Whole("clean", 1) != 0,
                Fuller = Whole("fuller", 1) != 0,
                CardWards = Whole("wards", 1) != 0,
                Already = Whole("already", 1) != 0,
                Later = Whole("later", 1) != 0, Trades = Whole("trades", 1) != 0,
                WiseLands = Whole("wiselands", 1) != 0, Second = Whole("second", 0) != 0, Safer = Whole("safer", 1) != 0, Pinned = Whole("pinned", 1) != 0, Returns = Whole("returns", 1) != 0, Gives = Whole("gives", 1) != 0, Open = Whole("open", 1) != 0, Used = Whole("used", 1) != 0,
                Held = Whole("held", 1) != 0, Exiled = Whole("exiled", 1) != 0, Reveals = Whole("reveals", 1) != 0, Partial = Whole("partial", 0) != 0, Arriving = Whole("arriving", 0) != 0, Within = Whole("within", 0) != 0, Hidden = Whole("hidden", 1) != 0, Doubled = Whole("doubled", 1) != 0, Unhurried = Whole("unhurried", 1) != 0, Valued = Whole("valued", 1) != 0, Through = Whole("through", 0) != 0, Dwindling = Whole("dwindling", 0) != 0, Dear = Whole("dear", 1) != 0, Ganged = Whole("ganged", 0) != 0, Twins = Whole("twins", 1) != 0, Level = Whole("level", 1) != 0, Mirrors = Whole("mirrors", 1) != 0, Fed = Whole("fed", 1) != 0, PutOff = Whole("putoff", 1) != 0, Tappers = Whole("tappers", 1) != 0, Spare = Whole("spare", 1) != 0, Order = Whole("order", 1) != 0, Along = Whole("along", 0) != 0, Lurks = Whole("lurks", 1) != 0, Lends = Whole("lends", 1) != 0, Midway = Whole("midway", 1) != 0, Blocked = Whole("blocked", 1) != 0, Finishes = Whole("finishes", 1) != 0, Better = Whole("better", 1) != 0, Lent = Whole("lent", 1) != 0, Pumps = Whole("pumps", 1) != 0, HeldAuras = Whole("heldauras", 0) != 0, Opening = Whole("opening", 1) != 0, Digs = Whole("digs", 1) != 0, Unused = Whole("unused", 1) != 0, Cycled = Whole("cycled", 1) != 0, Landed = Whole("landed", 1) != 0, Worn = Whole("worn", 1) != 0, Hasty = Whole("hasty", 0) != 0,
                Evaluator = own.TryGetValue("eval", out var path) ? Evaluator(path) : null,
                Decks = Whole("read", 1) != 0 ? deckModel.Value : null,
                Explore = Real("explore", arenaExplore),
                Leaf = own.TryGetValue("leaf", out var leaf) ? Evaluator(leaf) : null,
                LeafWeight = Real("leafweight", 0.5),
                Policy = own.TryGetValue("policy", out var policy) ? Policy(policy, own.GetValueOrDefault("policyjudge")) : null,
                PolicyWeight = Real("policyweight", 8),
                PolicyCut = Real("policycut", 0),
                ValueWeight = Real("valueweight", 0),
                LeafAt = Whole("leafat", 0),
                Lines = Whole("lines", 0) != 0,
                // (closedeals, closewithin, closeplans, closeturns, closeweight, closeseconds, closerolls, closethreads, closeplain; closejudge=MODEL.json: the second judge.)
                Strong = StrongChoice.Read(own.GetValueOrDefault, () => own.TryGetValue("closejudge", out var also) ? Evaluator(also) : null),
                Parallelism = own.TryGetValue("threads", out var threads) ? int.Parse(threads) : search.Parallelism,
            };
            var (iterations, explore, opponentLevels) = (Whole("iterations", options?.Rollouts ?? 0), Real("explore", 0.5), Whole("opplevels", 1) != 0);
            Func<int, IDecisionMaker> create = kind switch
            {
                "random" => s => new RandomAgent(s),
                "heuristic" => s => Heuristic(s),
                "search" => s => SearchAgent.Playing(Own, options with { Seed = s, RolloutPolicy = Whole("policyrolls", 0) != 0 && options.Policy is LearnedPolicy
                    ? r => new SearchAgent(Heuristic(r), options with { Seed = r, RolloutPolicy = Heuristic, Rollouts = 0, Parallelism = 1, Lines = false, Leaf = null, Explore = 0, Strong = null }) : Heuristic }, Heuristic),
                "search-random" => s => new SearchAgent(new RandomAgent(s), options with { Seed = s }),
                "tree" => s => new TreeSearchAgent(Heuristic(s), new TreeSearchOptions(
                    Iterations: iterations, Horizon: options.Horizon, Exploration: explore, OpponentLevels: opponentLevels,
                    TargetOptions: options.TargetOptions, MaxCandidates: options.MaxCandidates, Seed: s, Evaluator: options.Evaluator,
                    RolloutPolicy: Heuristic)),
                _ => throw new ArgumentException($"unknown agent {kind}: random, heuristic, search, search-random or tree"),
            };
            var shown = new Dictionary<string, object> { ["kind"] = kind };
            if (searching)
            {
                if (kind == "tree")
                    (shown["iterations"], shown["explore"], shown["opplevels"]) = (iterations, explore, opponentLevels);
                else
                    shown["rollouts"] = options.Rollouts;
                shown["horizon"] = options.Horizon;
                shown["candidates"] = options.MaxCandidates;
                shown["targets"] = options.TargetOptions;
                shown["combat"] = options.Combat;
                if (kind != "tree")
                {
                    (shown["holdinstants"], shown["restrain"], shown["savetricks"], shown["subsets"], shown["declare"], shown["moreblocks"], shown["patient"], shown["holdmana"], shown["equiponce"], shown["careful"]) = (options.HoldInstants, Whole("restrain", 0) != 0, options.SaveTricks, options.Subsets, options.Declare, options.MoreBlocks, options.Patient, options.HoldMana, options.EquipOnce, options.Careful);
                    (shown["scaled"], shown["timely"], shown["unforced"], shown["thrift"], shown["gangs"], shown["clean"], shown["fuller"]) = (options.Scaled, options.Timely, options.Unforced, options.Thrift, options.Gangs, options.Clean, options.Fuller);
                    (shown["fed"], shown["putoff"], shown["tappers"], shown["spare"], shown["order"], shown["along"], shown["opening"], shown["arriving"], shown["opens"], shown["lurks"], shown["ambush"], shown["kills"], shown["lends"], shown["midway"], shown["blocked"], shown["heldauras"], shown["finishes"], shown["lent"], shown["pumps"]) = (options.Fed, options.PutOff, options.Tappers, options.Spare, options.Order, options.Along, options.Opening, options.Arriving, opens, options.Lurks, ambush, kills, options.Lends, options.Midway, options.Blocked, options.HeldAuras, options.Finishes, options.Lent, options.Pumps);
                    (shown["held"], shown["exiled"], shown["reveals"], shown["partial"], shown["within"], shown["hidden"], shown["doubled"], shown["unhurried"], shown["valued"], shown["through"], shown["dwindling"], shown["dear"], shown["ganged"], shown["twins"], shown["level"], shown["mirrors"], shown["spared"], shown["picks"]) = (options.Held, options.Exiled, options.Reveals, options.Partial, options.Within, options.Hidden, options.Doubled, options.Unhurried, options.Valued, options.Through, options.Dwindling, options.Dear, options.Ganged, options.Twins, options.Level, options.Mirrors, Whole("spared", 1) != 0, Whole("picks", 1) != 0);
                    shown["hasty"] = options.Hasty;
                    shown["worn"] = options.Worn;
                    shown["better"] = options.Better;
                    shown["landed"] = options.Landed;
                    shown["cycled"] = options.Cycled;
                    shown["unused"] = options.Unused;
                    shown["digs"] = options.Digs;
                    shown["explore"] = options.Explore;
                    shown["close"] = options.Strong is { } played ? $"{played.Deals} deals, within {played.Within}, {played.Plans} plans, {played.Turns} turns, weight {played.Weight}, {played.Rollouts} rollouts{(played.Plain ? " (plain)" : "")}, {played.Seconds} s, {own.GetValueOrDefault("closejudge") ?? "no second judge"}" : "off";
                    shown["policyjudge"] = own.GetValueOrDefault("policyjudge") ?? "none";
                    (shown["leaf"], shown["leafweight"], shown["policy"], shown["policyweight"], shown["policycut"], shown["valueweight"], shown["policyrolls"], shown["lines"], shown["leafat"]) = (own.GetValueOrDefault("leaf") ?? "none", options.LeafWeight, own.GetValueOrDefault("policy") ?? "none", options.PolicyWeight, options.PolicyCut, options.ValueWeight, Whole("policyrolls", 0) != 0, options.Lines, options.LeafAt);
                    (shown["pairs"], shown["people"], shown["wards"]) = (Whole("pairs", 0) != 0, Whole("people", 0) != 0, Whole("wards", 1) != 0);
                    (shown["wiselands"], shown["wisecosts"], shown["second"], shown["safer"], shown["pinned"], shown["returns"], shown["gives"], shown["open"], shown["used"]) = (options.WiseLands, Whole("wisecosts", 1) != 0, options.Second, options.Safer, options.Pinned, options.Returns, options.Gives, options.Open, options.Used);
                    (shown["prune"], shown["prior"], shown["keystops"], shown["skips"], shown["holdtricks"], shown["keepprior"]) = (options.Prune, options.PriorMargin, options.KeyStops, options.PastSkips, options.HoldTricks, options.KeepPrior);
                }
                shown["eval"] = own.GetValueOrDefault("eval") ?? "standard";
                shown["read"] = options.Decks is null ? "knows the opponent's list (cheat)" : "guesses the opponent's deck";
                shown["threads"] = options.Parallelism?.ToString() ?? "all cores";
            }
            if (kind is "heuristic" or "search" or "tree")
            {
                (shown["instants"], shown["abilities"], shown["extra"], shown["yes"], shown["equips"]) = (instants, abilities, extra, yes, Whole("equips", 0) != 0);
                (shown["roles"], shown["lands"], shown["abilityroles"], shown["mulligan"]) = (roles, lands, abilityRoles, mulligan);
                (shown["fetch"], shown["animate"], shown["ramp"], shown["reanimate"], shown["removalworth"], shown["tricks"], shown["names"], shown["discard"], shown["scaling"], shown["mullcolors"], shown["curve"]) = (fetch, animate, ramp, reanimate, worth, tricks, names, discard, scaling, mullColors, curve);
            }
            if (kind is "heuristic" or "search" or "tree")
                (shown["doors"], shown["discards"]) = (Whole("doors", 1) != 0, Whole("discards", 1) != 0);
            // Which were set rather than left at their defaults: this agent's own, or the arena's for every agent.
            shown["given"] = own.Keys.Concat(searching ? arenaGiven : []).Distinct().ToList();
            return (create, shown, own);
        }
        // An agent's settings with the arena's that hold for it, as a recording names who played (threads change no choice).
        string Teacher(string spec) => string.Join(',', arenaGiven.Where(x => !spec.Split(',').Any(s => s.StartsWith(x + "="))).Select(x => $"{x}={options[x]}").Prepend(string.Join(',', spec.Split(',').Where(x => !x.StartsWith("threads=")))));
        IDecisionMaker Make(string spec, int agentSeed) => Configure(spec).Create(agentSeed);
        if (making is not null)
        {
            making(spec => Configure(spec) is var made ? (made.Create, made.Shown, () => made.Own.Unasked.ToList()) : default);
            return;
        }

        BoardEvaluator Evaluator(string path)
        {
            lock (evaluators)
                return evaluators.TryGetValue(path, out var known) ? known : evaluators[path] = BoardEvaluator.Default.WithJson(File.ReadAllText(File.Exists(path) || !Path.IsPathRooted(path) ? path : Path.Combine("evals", Path.GetFileName(path))));
        }

        // A model's file and that of the judge it hears, or long:ROLLOUTS:HORIZON:NOISE, the stand-in that searches long.
        IPolicy Policy(string spec, string judge)
        {
            if (spec.Split(':') is ["long", var many, var far, var noise])
                return new LongSearchPolicy(int.Parse(many), int.Parse(far), double.Parse(noise, System.Globalization.CultureInfo.InvariantCulture));
            lock (evaluators)
            {
                if (policies.TryGetValue(spec + " " + judge, out var known))
                    return known;
                var model = Load(spec);
                return policies[spec + " " + judge] = model.Hears && judge is null ? throw new ArgumentException($"{spec} hears a judge: policyjudge=MODEL") : new LearnedPolicy(model, judge is null ? null : Load(judge));
            }

            static PolicyModel Load(string path) => PolicyModel.Load(File.Exists(path) || !Path.IsPathRooted(path) ? path : Path.Combine("evals", Path.GetFileName(path)));
        }

        foreach (var (side, spec) in new[] { ("a", a), ("b", b) })
        {
            // (Some are asked for only as an agent is made.)
            var made = Configure(spec);
            made.Create(0);
            if (made.Own.Unasked.ToList() is { Count: > 0 } unknown)
                throw new ArgumentException($"{side}={spec}: no agent of this kind has {string.Join(", ", unknown)}");
        }

        var deckPairs = DeckPairs(rulesPath, options.GetValueOrDefault("decks"), Number("coherent", 1) != 0, seed, pairs, options.GetValueOrDefault("deck"));
        var clock = Stopwatch.StartNew();
        // Game 2p has agent A going first with deck A; game 2p + 1 has agent B going first with deck A.
        var played = new (string Outcome, int Turn, SearchStats Stats)[pairs * 2];
        var errors = new System.Collections.Concurrent.ConcurrentBag<string>();
        // With stop=1, no more games start once the pairs one side took say who's better at 99% (and at least ten were
        // taken): a clear result needs far fewer pairs than a close one. The stricter interval pays for looking often.
        var stopEarly = Number("stop", 0) != 0;
        var stoppedAt = 0;
        // against=control.txt or against=SPEC (PairedControl): the same games played by a baseline in A's place; with
        // stop=1, games stop once the games whose outcome changed say which is better at 99% (z 2.576, at least 20 changed).
        double?[] control = null;
        using var stop = new CancellationTokenSource();
        // Games are handed out in order, to this machine's threads and (workers=1) to the bot workers' batches alike.
        var queue = new ArenaWorkers.GameQueue(pairs * 2);

        var recording = Text("record", "") is not ("" or "0");
        var comparing = Text("compare", "") is not ("" or "0");
        // What b has otherwise than a: each a setting to ask after.
        var otherwise = b.Split(',').Skip(1).Except(a.Split(',')).ToList();
        ComparedChoices.Setup asked = null;
        if (comparing)
        {
            otherwise = [.. otherwise.Where(x => !x.StartsWith("build=")), .. Text("parts", "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => $"build={x}")];
            if (otherwise.Count == 0 && !b.Contains(",build="))
                throw new ArgumentException("compare: b has no setting that a hasn't");
            asked = Comparing(Make, a, b, otherwise, [.. Text("strongbot", "search,rollouts=8,holdtricks=1,holdinstants=1,restrain=1").Split(';').Select(x => x + ",threads=1")], Number("votes", 8), Number("strong", 40), Number("strongturns", 15),
                double.Parse(Text("share", "1"), System.Globalization.CultureInfo.InvariantCulture), each: Text("parts", "") != "", near: Number("near", 0) != 0);
        }
        // (What records or compares a bot's choices reads this build's types.)
        if ((recording || Number("parted", 0) > 0) && $",{a},{b}".Contains(",build=") || comparing && a.Contains(",build="))
            throw new ArgumentException("record, parted and compare's a know only this build's bots: not with build=");
        static SearchStats Of(IDecisionMaker agent) => (Counted(agent) ?? OtherBuild.Counted(agent)) is { } x ? new SearchStats { Searched = x.Searched, Seconds = x.Seconds, Rollouts = x.Rollouts, FailedRollouts = x.Failed } : null;
        var (searchedByA, secondsOfA) = (0, 0.0);
        GameResult Play(int g)
        {
            var pairSeed = seed + g / 2;
            var aFirst = g % 2 == 0;
            // (swapped=1: each with the other's luck, so that a and b named the other way round play the same games, 2p + 1 for 2p.)
            var swapped = Number("swapped", 0) != 0 ? 1 : 0;
            var agentA = Make(a, pairSeed * 2 + 1 + swapped);
            var agentB = Make(comparing ? a : b, pairSeed * 2 + 2 - swapped);
            // (A copy with nothing remembered at each choice, so what B's would do follows from the position alone.)
            var turns = Text("partedturns", "0-999").Split('-').Select(int.Parse).ToList();
            var parting = !comparing && Number("parted", 0) is > 0 and var playouts && agentA is SearchAgent partingFrom && agentB is SearchAgent
                ? new PartedChoices(partingFrom, [.. Text("partedwith", b).Split(';').Select(x => (x, (Func<SearchAgent>)(() => (SearchAgent)(x == "again" ? Make(a, unchecked(pairSeed * 2 + 500_000_001)) : Make(x, pairSeed * 2 + 1)))))],
                    playouts, Number("partedstrong", 0), [.. Text("strongbot", "search,rollouts=8").Split(';').Select(x => (Func<int, IDecisionMaker>)(s => Make(x + ",threads=1", s)))],
                    Text("partedat", null) is { } step ? Enum.Parse<Step>(step) : null, turns[0], turns[^1],
                    Text("partedwhere", null) switch { null => null, "offered" => PartedChoices.Offered, "equipment" => PartedChoices.Equipment, "modal" => PartedChoices.Modal, "flow" => PartedChoices.Flow, "rest" => (state, player) => !PartedChoices.Offered(state, player), "unequipped" => (state, player) => !PartedChoices.Equipment(state, player), var other => throw new ArgumentException($"partedwhere={other}: offered, equipment, modal, flow, rest or unequipped") }) : null;
            IDecisionMaker[] agents = aFirst ? [(IDecisionMaker)parting ?? agentA, agentB] : [agentB, (IDecisionMaker)parting ?? agentA];
            var thread = new ComparedChoices.Thread();
            if (comparing)
                agents = [.. agents.Select((x, seat) => new ComparedChoices(asked, thread, (SearchAgent)x, asked.B(pairSeed * 2 + 1 + seat), g, deckPairs[g / 2][seat].PlayerName, deckPairs[g / 2][1 - seat].PlayerName))];
            var seatA = new PlayerId(aFirst ? 0 : 1);
            // The decisions searched, with who decided: the states are kept as they were, and written out at the end, when it's known who won.
            var searchedDecisions = new List<SearchedDecision>();
            if (recording)
                foreach (var agent in agents.OfType<SearchAgent>())
                    agent.OnSearched = searchedDecisions.Add;
            // (The longest one answer of each took, timed from outside so that another build's bot is measured the same way.)
            var timed = agents.Select(x => new Timed(x)).ToList();
            var game = Game.Start(deckPairs[g / 2], [.. timed], pairSeed, mulligans: Number("mulligans", 1) != 0);
            var wall = Stopwatch.StartNew();
            string outcome, error = null;
            try
            {
                game.Run(maxTurns);
                outcome = game.State.Winner == seatA ? "won" : game.State.Winner is null ? "drew" : "lost";
            }
            catch (Exception ex)
            {
                outcome = $"threw ({ex.GetType().Name})";
                // The type and the message's first two clauses (for a runaway turn, what was activated most): enough to find the bug, no game log.
                error = $"{ex.GetType().Name}: {string.Join(";", ex.Message.Split((char)10)[0].Split(';').Take(2))}";
                if (Number("verbose", 0) != 0)
                    Console.WriteLine($"game {g}: {ex.Message}{(char)10}{string.Join((char)10, (ex.StackTrace ?? "").Split((char)10).Take(6))}");
            }
            var stats = new SearchStats();
            foreach (var searched in new[] { agentA, agentB }.Select(Of).OfType<SearchStats>())
            {
                stats.Searched += searched.Searched;
                stats.Seconds += searched.Seconds;
                stats.Rollouts += searched.Rollouts;
                stats.FailedRollouts += searched.FailedRollouts;
            }
            var seconds = Math.Round(wall.Elapsed.TotalSeconds, 1);
            // The game itself in a few letters: the same in two runs only when all that happened in it was.
            var moves = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', game.Log))))[..16];
            if (comparing)
                thread.Lines.Add(JsonSerializer.Serialize(new ComparedChoices.Finished(g, [.. deckPairs[g / 2].Select(x => x.PlayerName)], agents.OfType<ComparedChoices>().Sum(x => x.Choices), game.State.Turn, error, seconds, agents.OfType<ComparedChoices>().Sum(x => x.Near)), ComparedChoices.Json));
            var (record, writing) = ((byte[])null, Stopwatch.StartNew());
            if (searchedDecisions.Count > 0 && error is null)
                record = GameRecordFile.Pack(string.Concat(searchedDecisions.Select((x, d) => DecisionRecord.Line(x, $"{seed}-{g}", d, deckPairs[g / 2][x.Player.Value].PlayerName, deckPairs[g / 2][1 - x.Player.Value].PlayerName,
                    game.State.Winner is not { } winner ? 0.5 : winner == x.Player ? 1 : 0, game.State.Turn, Teacher(x.Player == seatA ? a : b)) + "\n")), packed: true);
            return new GameResult(g, outcome, game.State.Turn, stats.Searched, stats.Seconds, stats.Rollouts, stats.FailedRollouts, error, seconds, record, recording ? Math.Round(writing.Elapsed.TotalSeconds, 3) : 0, SearchedByA: Of(agentA)?.Searched ?? 0, SecondsOfA: Of(agentA)?.Seconds ?? 0, Moves: moves, Parted: parting?.Found, Asked: parting?.Asked, Made: parting?.Made, Compared: comparing ? [.. thread.Lines] : null,
                SlowestOfA: Math.Round(timed[seatA.Value].Longest.TotalSeconds, 2), SlowestOfB: Math.Round(timed[1 - seatA.Value].Longest.TotalSeconds, 2));
        }
        var parted = new List<(int Pair, PartedChoice Choice)>();

        GameRecordFile records = null;
        var (playing, recordingTook) = (0.0, 0.0);
        void Record(GameResult result, string machine)
        {
            var g = result.Game;
            // A game played twice (a straggler's copy, ArenaWorkers) counts once.
            if (!queue.Finish(g))
                return;
            if (result.Error is not null)
                errors.Add(result.Error);
            // (A game's lines together, its end last: one cut short is played again.)
            if (result.Compared is not null)
                lock (played)
                    File.AppendAllText(Text("compare", null), string.Join('\n', result.Compared) + "\n");
            if (records is not null && result.Lines is not null)
                records.Add(result.Lines);
            lock (played)
                (playing, recordingTook, searchedByA, secondsOfA) = (playing + result.Wall, recordingTook + result.Recording, searchedByA + result.SearchedByA, secondsOfA + result.SecondsOfA);
            played[g] = (result.Outcome, result.Turn, new SearchStats { Searched = result.Searched, Seconds = result.Seconds, Rollouts = result.Rollouts, FailedRollouts = result.FailedRollouts });
            foreach (var choice in result.Parted ?? [])
            {
                lock (parted)
                    parted.Add((g / 2, choice));
                RunLog.Current?.Event("parted", new { game = g, result.Outcome, choice });
            }
            if (result.Asked is { Count: > 0 } || result.Made is { Count: > 0 } && options.ContainsKey("partedat"))
                RunLog.Current?.Event("attacks", new { game = g, asked = result.Asked, made = result.Made });
            // Progress on stderr: a game still running long after the rest is a loop to look at, and results so far survive a stopped run.
            Console.Error.WriteLine($"[{clock.Elapsed.TotalMinutes:F1} min] game {g + 1} ({deckPairs[g / 2][g % 2].PlayerName} for A, {(g % 2 == 0 ? "first" : "second")}) on {machine}: {result.Outcome} on turn {result.Turn}");
            RunLog.Current?.Event("game", new { result.Game, result.Outcome, result.Turn, result.Searched, result.Seconds, result.Rollouts, result.FailedRollouts, result.Error, result.Wall, result.Moves, result.SearchedByA, result.SecondsOfA, result.SlowestOfA, result.SlowestOfB, machine, deck = deckPairs[g / 2][g % 2].PlayerName, opponentDeck = deckPairs[g / 2][1 - g % 2].PlayerName, first = g % 2 == 0 });
            if (stopEarly && control is not null)
                lock (played)
                {
                    var (better, worse) = PairedControl.Compare(control, played.Select(x => x.Outcome).ToList());
                    if (better + worse >= 20 && PairedControl.SignTest(better, worse).Z >= 2.576 && !stop.IsCancellationRequested)
                    {
                        stoppedAt = better + worse;
                        RunLog.Current?.Event("stopped", new { changed = better + worse, better, worse });
                        stop.Cancel();
                    }
                }
            else if (stopEarly)
                lock (played)
                {
                    var (sweptBy, sweptOf) = (0, 0);
                    for (var p = 0; p < pairs; p++)
                        if (played[2 * p].Outcome is { } first && played[2 * p + 1].Outcome is { } second)
                        {
                            var won = (first == "won" ? 1 : first == "drew" ? 0.5 : 0) + (second == "won" ? 1 : second == "drew" ? 0.5 : 0);
                            if (won == 2) { sweptBy++; sweptOf++; }
                            else if (won == 0) sweptOf++;
                        }
                    var (low99, high99) = Wilson(sweptBy, sweptOf, 2.576);
                    if (sweptOf >= 10 && (low99 > 0.5 || high99 < 0.5) && !stop.IsCancellationRequested)
                    {
                        stoppedAt = sweptOf;
                        RunLog.Current?.Event("stopped", new { pairs = sweptOf, sweptByA = sweptBy, low99, high99 });
                        stop.Cancel();
                    }
                }
        }

        // games=0-7,12: a worker's share (ArenaWorkers): play only those, one result line each, and no summary.
        if (options.TryGetValue("games", out var only))
        {
            var chosen = ArenaWorkers.ParseGames(only).Where(g => g >= 0 && g < pairs * 2).ToList();
            Parallel.ForEach(chosen, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Number("parallel", 4)) },
                g => Console.WriteLine(ArenaWorkers.Line(Play(g))));
            return;
        }

        if (Text("only", null) is { } wanted)
        {
            var kept = ArenaWorkers.ParseGames(wanted).ToHashSet();
            foreach (var g in Enumerable.Range(0, pairs * 2).Where(g => !kept.Contains(g)))
                queue.Skip(g);
        }
        if (comparing)
        {
            // One game a pair: with a in both seats, the second would be the first once more.
            for (var g = 1; g < pairs * 2; g += 2)
                queue.Skip(g);
            var file = Text("compare", null);
            var head = Heading(asked, a, b, seed, Text("decks", ""), Text("strongbot", ""));
            var before = File.Exists(file) ? File.ReadAllLines(file) : [];
            if (before.Length > 0 && before[0] != head)
                throw new ArgumentException($"{file} is another run's: {before[0]}. Give this one a file of its own.");
            if (before.Length == 0)
                File.WriteAllText(file, head + "\n");
            foreach (var line in before.Where(x => x.StartsWith("{\"done\"", StringComparison.Ordinal)))
                queue.Skip(JsonSerializer.Deserialize<ComparedChoices.Finished>(line, ComparedChoices.Json).Done);
        }

        if (Text("against", null) is { } against)
            control = PairedControl.Load(rulesPath, against, settings, pairs * 2);

        if (recording)
        {
            records = new GameRecordFile(Text("record", null), seed);
            foreach (var (g, known) in records.Before)
            {
                // Another run's file, by its seed the same: not to be mixed.
                var isA = known.Player == (g % 2 == 0 ? 0 : 1);
                if (g >= pairs * 2)
                    continue;
                if (known.Teacher != Teacher(isA ? a : b) || known.Own != deckPairs[g / 2][known.Player].PlayerName || known.Theirs != deckPairs[g / 2][1 - known.Player].PlayerName)
                    throw new ArgumentException($"{Text("record", null)} is another run's: game {g} there is {known.Teacher} with {known.Own} against {known.Theirs}. Give this one a file of its own.");
                played[g] = (known.Won == 0.5 ? "drew" : known.Won == 1 == isA ? "won" : "lost", known.Turns, new SearchStats());
                queue.Skip(g);
            }
            if (records.Before.Count > 0)
                Console.Error.WriteLine($"Going on with {Text("record", null)}: {records.Before.Count} games there.");
        }

        RunLog.Start("arena", new
        {
            // What the run is meant to show, for the monitor: why="control for the LandsInHand pairs".
            why = Text("why", null),
            rules = Path.GetFullPath(rulesPath),
            a,
            b,
            agents = new { a = Configure(a).Shown, b = Configure(b).Shown },
            pairs,
            games = pairs * 2,
            seed,
            maxTurns,
            decks = Text("decks", Number("coherent", 1) != 0 ? "coherent corpus decks" : "any-color corpus decks"),
            stopEarly,
            parallel = Number("parallel", Math.Max(1, Environment.ProcessorCount / 2)),
            workers = Text("workers", "0"),
            settings = options,
            deckPairs = deckPairs.Select(x => new[] { x[0].PlayerName, x[1].PlayerName }),
        });
        // This machine plays half its cores' worth of games at once, as each worker does: a game averages about a core (a quarter left
        // most of a machine idle once Windows stopped confining the arena to efficiency cores; see FullSpeed).
        var here = Number("parallel", Math.Max(1, Environment.ProcessorCount / 2));
        void PlayHere(int threads) => Parallel.For(0, threads, _ =>
        {
            while (!stop.IsCancellationRequested && queue.TryTake(out var g))
            {
                Record(Play(g), Environment.MachineName);
                queue.Release([g]);
            }
        });
        if (Text("workers", "0") is "0" or "")
            PlayHere(here);
        else
        {
            // workers=1: this machine is one more box, like each worker: it takes batches from the same queue and plays
            // them in a process of its own, which is stopped if another box finishes them first. parallel=0 leaves it out.
            try
            {
                ArenaWorkers.Run(Text("workers", "1"), rulesPath, settings, a, b, here, queue, Record, stop.Token).Wait();
            }
            // stop=1 cancels the boxes' batches: the games played so far are the result.
            catch (AggregateException e) when (stop.IsCancellationRequested && e.Flatten().InnerExceptions.All(x => x is OperationCanceledException))
            {
            }
            // Every box gave up: the rest are played here.
            if (!queue.AllDone && !stop.IsCancellationRequested)
                PlayHere(Math.Max(1, here));
        }

        if (comparing)
        {
            foreach (var line in ComparedChoices.Summary(File.ReadLines(Text("compare", null))))
                Console.WriteLine(line);
            foreach (var group in errors.GroupBy(x => x).OrderByDescending(x => x.Count()).Take(5))
                Console.WriteLine($"  {group.Count()} threw: {group.Key}");
            return;
        }

        records?.Dispose();
        int wins = 0, losses = 0, draws = 0, failed = 0, sweeps = 0, swept = 0, splits = 0;
        // A's points by the deck it played: game 2p has A on deck 0 of pair p, game 2p + 1 on deck 1.
        var byDeck = new Dictionary<string, (double Points, int Games)>();
        var total = new SearchStats();
        var unfinished = 0;
        for (var p = 0; p < pairs; p++)
        {
            if (played[2 * p].Outcome is null || played[2 * p + 1].Outcome is null)
            {
                unfinished++;
                continue;
            }
            var line = $"pair {p + 1,3} ({deckPairs[p][0].PlayerName} / {deckPairs[p][1].PlayerName}):";
            var points = 0.0;
            foreach (var g in new[] { 2 * p, 2 * p + 1 })
            {
                var (outcome, turn, stats) = played[g];
                switch (outcome)
                {
                    case "won": wins++; points += 1; break;
                    case "lost": losses++; break;
                    case "drew": draws++; points += 0.5; break;
                    default: failed++; break;
                }
                var deckName = deckPairs[p][g % 2].PlayerName;
                var (deckPoints, deckGames) = byDeck.GetValueOrDefault(deckName);
                byDeck[deckName] = (deckPoints + (outcome == "won" ? 1 : outcome == "drew" ? 0.5 : 0), deckGames + 1);
                total.Searched += stats.Searched;
                total.Seconds += stats.Seconds;
                total.Rollouts += stats.Rollouts;
                total.FailedRollouts += stats.FailedRollouts;
                line += $"  A {(g % 2 == 0 ? "first" : "second")} {outcome} on turn {turn}";
            }
            if (points == 2)
                sweeps++;
            else if (points == 0)
                swept++;
            else
                splits++;
            Console.WriteLine(line);
        }

        var summary = new List<string>();
        void Say(string line)
        {
            Console.WriteLine(line);
            summary.Add(line);
        }
        var games = wins + losses + draws;
        var decided = wins + losses;
        var (low, high) = Wilson(wins, decided);
        Say($"A = {a} against B = {b}{(a.StartsWith("search") || b.StartsWith("search") ? $" (rollouts {search.Rollouts}, horizon {search.Horizon}, combat plans {(search.Combat ? "on" : "off")})" : "")}, {pairs * 2} games to turn {maxTurns}:");
        if (unfinished > 0)
            Say(options.ContainsKey("only") ? $"  Only the games asked for: {unfinished} pairs not played." : control is not null
                ? $"  Stopped early: {stoppedAt} games changed from the control settled it at 99%; {unfinished} pairs not played or not finished."
                : $"  Stopped early: {stoppedAt} pairs one side took settled it at 99%; {unfinished} pairs not played or not finished.");
        Say($"  A won {wins}, lost {losses}, drew {draws}; {failed} threw.");
        // A pair is both agents playing both decks: winning both is an edge the decks didn't give; a split is the decks deciding.
        var (pairLow, pairHigh) = Wilson(sweeps, sweeps + swept);
        Say($"  Deck pairs: A won both {sweeps}, B won both {swept}, split {splits}; A took {(sweeps + swept == 0 ? 0 : sweeps / (double)(sweeps + swept)):P1} of the pairs one side took (95% interval {pairLow:P1} to {pairHigh:P1}).");
        Say($"  Score {(games == 0 ? 0 : (wins + draws / 2.0) / games):P1} (draws half); decided games won {(decided == 0 ? 0 : wins / (double)decided):P1} (95% interval {low:P1} to {high:P1}).");
        if (total.Searched > 0)
            Say($"  {total.Searched:N0} searched decisions, {total.Seconds / total.Searched * 1000:N0} ms each; {total.Rollouts:N0} rollouts, {total.FailedRollouts:N0} failed.");
        // (Finished games of unfinished pairs count here too.)
        var (searchedByB, secondsOfB) = (played.Sum(x => x.Stats?.Searched ?? 0) - searchedByA, played.Sum(x => x.Stats?.Seconds ?? 0) - secondsOfA);
        if (searchedByA > 0 && searchedByB > 0)
            Say($"  A took {secondsOfA / searchedByA * 1000:N0} ms a searched decision ({searchedByA:N0}), B {secondsOfB / searchedByB * 1000:N0} ms ({searchedByB:N0}).");
        if (Number("parted", 0) > 0)
            PartedChoices.Tell(parted, searchedByA, Say);
        if (records is not null)
            Say($"  Recorded {records.Games} games{(records.Before.Count > 0 ? $" beside the {records.Before.Count} there" : "")} in {Text("record", null)}, {records.Bytes / 1024.0 / Math.Max(1, records.Games):N0} KB a game; writing them out took {recordingTook / Math.Max(0.1, playing):P2} of the games' time.");
        if (byDeck.Count <= 60)
            Say("  A's score by the deck A played: " + string.Join("; ", byDeck.OrderByDescending(x => x.Value.Points / x.Value.Games).Select(x => $"{x.Key} {x.Value.Points / x.Value.Games:P0} of {x.Value.Games}")));
        if (control is not null)
        {
            // Paired with the control: only the games both finished, A's deck named as in "A's score by the deck".
            var outcomes = played.Select(x => x.Outcome).ToList();
            var (better, worse) = PairedControl.Compare(control, outcomes);
            var compared = Enumerable.Range(0, outcomes.Count).Where(g => control[g] is not null && PairedControl.Points(outcomes[g] ?? "") is not null).ToList();
            var (_, p) = PairedControl.SignTest(better, worse);
            Say($"  Against the control ({Text("against", null)}): {compared.Count} games both played, A scored {compared.Average(g => PairedControl.Points(outcomes[g])!.Value):P1} against {compared.Average(g => control[g]!.Value):P1}; {better + worse} changed outcome, {better} better and {worse} worse (sign test p = {p:F2}).");
            var changedByDeck = compared.Where(g => PairedControl.Points(outcomes[g]) != control[g])
                .GroupBy(g => deckPairs[g / 2][g % 2].PlayerName)
                .Select(x => (Deck: x.Key, Better: x.Count(g => PairedControl.Points(outcomes[g]) > control[g]), Worse: x.Count(g => PairedControl.Points(outcomes[g]) < control[g])))
                .OrderByDescending(x => x.Better + x.Worse).ToList();
            if (changedByDeck.Count > 0)
                Say("  Changed games by A's deck (better-worse): " + string.Join("; ", changedByDeck.Select(x => $"{x.Deck} {x.Better}-{x.Worse}")));
        }
        foreach (var error in errors.GroupBy(x => x).OrderByDescending(x => x.Count()))
            Say($"  threw {error.Count()}×: {error.Key}");
        Say($"  {clock.Elapsed.TotalMinutes:N1} min");
        RunLog.Current?.Event("end", new { summary, minutes = Math.Round(clock.Elapsed.TotalMinutes, 1), wins, losses, draws, failed, sweeps, swept, splits, stoppedEarly = unfinished > 0 });
    }

    /// <summary>
    /// The decks for each pair: two playable tournament decks of different archetypes from <c>decks/&lt;format&gt;</c> when
    /// <paramref name="format"/> is given (see <see cref="NetDecks"/>), else random corpus decks.
    /// </summary>
    /// <summary>
    /// The decks of each pair: from the corpus, or of a format's playable lists two of different archetypes. With
    /// <paramref name="archetype"/> (any part of its name), every pair's first deck is of that archetype, so an arena
    /// measures a change that matters to one deck (each pair is played from both sides, so A plays it in half the games).
    /// </summary>
    internal static Deck[][] DeckPairs(string rulesPath, string format, bool coherent, int seed, int pairs, string archetype = null)
    {
        if (format is null)
        {
            var corpus = new CorpusDecks(rulesPath);
            return Enumerable.Range(0, pairs).Select(p => coherent ? corpus.Coherent(seed + p) : corpus.For(seed + p)).ToArray();
        }
        var playable = NetDecks.Load(rulesPath, "decks").Where(x => x.Format == format && x.Playable).ToList();
        Console.WriteLine($"{playable.Count} playable {format} decks in {playable.Select(x => x.Archetype).Distinct().Count()} archetypes");
        return Enumerable.Range(0, pairs).Select(p =>
        {
            var rng = new Random(seed + p);
            var firsts = archetype is null ? playable : playable.Where(x => x.Archetype.Contains(archetype, StringComparison.OrdinalIgnoreCase)).ToList();
            if (firsts.Count == 0)
                throw new ArgumentException($"no playable {format} deck matches deck={archetype}");
            var first = firsts[rng.Next(firsts.Count)];
            var others = playable.Where(x => x.Archetype != first.Archetype).ToList();
            var second = others[rng.Next(others.Count)];
            return new[] { first.Deck, second.Deck };
        }).ToArray();
    }

    /// <summary>The Wilson score interval for a proportion, at 95%.</summary>
    static (double Low, double High) Wilson(int successes, int trials, double Z = 1.96)
    {
        if (trials == 0)
            return (0, 1);
        var p = successes / (double)trials;
        var denominator = 1 + Z * Z / trials;
        var centre = (p + Z * Z / (2 * trials)) / denominator;
        var half = Z * Math.Sqrt(p * (1 - p) / trials + Z * Z / (4.0 * trials * trials)) / denominator;
        return (centre - half, centre + half);
    }
}

/// <summary>A player whose longest answer is timed.</summary>
sealed class Timed(IDecisionMaker inner) : IGameDecisionMaker
{
    public TimeSpan Longest { get; private set; }

    public DecisionResponse Decide(GameState state, Decision decision) => Time(() => inner.Decide(state, decision));

    public DecisionResponse Decide(Game game, Decision decision) => Time(() => inner is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : inner.Decide(game.State, decision));

    DecisionResponse Time(Func<DecisionResponse> answer)
    {
        var started = Stopwatch.GetTimestamp();
        var response = answer();
        var took = Stopwatch.GetElapsedTime(started);
        Longest = took > Longest ? took : Longest;
        return response;
    }
}

/// <summary>One arena game's result, as a worker reports it.</summary>
/// <param name="Lines">With <c>record</c>, the game's searched decisions (<see cref="DecisionRecord"/>), packed.</param>
/// <param name="Moves">What its log comes to in sixteen letters: the same for two games only when they went alike to the last event.</param>
sealed record GameResult(int Game, string Outcome, int Turn, int Searched, double Seconds, int Rollouts, int FailedRollouts, string Error, double Wall = 0, byte[] Lines = null, double Recording = 0, int SearchedByA = 0, double SecondsOfA = 0, IReadOnlyList<PartedChoice> Parted = null, IReadOnlyList<AskedAttack> Asked = null, IReadOnlyList<MadeAttack> Made = null, string[] Compared = null, string Moves = null, double SlowestOfA = 0, double SlowestOfB = 0);
