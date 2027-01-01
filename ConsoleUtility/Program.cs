using Glyphotype;
using Glyphotype.GlyphAnalysisDTOs;
using Glyphotype.Interfaces;
using MTGGlyphs.Data;

namespace ConsoleUtility;

internal class Program
{
    static CardDataGetter _cardDataGetter = new(GlobalSettings.Current);

    static void Main(string[] args)
    {
        // Training runs for hours in the background: keep Windows from confining it to efficiency cores.
        FullSpeed.Request();
        switch (args.FirstOrDefault())
        {
            case "score":
                PrintMdlScore(args.ElementAtOrDefault(1));
                break;

            // bench [every] [dump-path]: measures the engine on every Nth card (10 by default), and dumps the sample's parses to a file if given.
            case "bench":
                Bench.Run(_cardDataGetter, int.TryParse(args.ElementAtOrDefault(1), out var every) ? every : 10, args.ElementAtOrDefault(2));
                break;

            // replay history.json step [every] [working.json]: times one step of a workspace's history as evaluate runs it, part by part.
            case "replay":
                Replay.Run(_cardDataGetter, args[1], int.Parse(args[2]), int.TryParse(args.ElementAtOrDefault(3), out var everyNth) ? everyNth : 1, args.ElementAtOrDefault(4));
                break;

            // lengthcheck: every type's counted pattern length against the written-out one.
            case "lengthcheck":
                LengthCheck.Run();
                break;

            // check TypeName "text": the type's plan against its flattened regex on one text, at every clause start.
            case "check":
                MatchCheck.Run(args[1], args[2], _cardDataGetter, int.TryParse(args.ElementAtOrDefault(3), out var warm) ? warm : 0);
                break;

            // plancheck [count]: every type's plan built by walking its whole graph, against the one built by calling nested glyphs' plans.
            case "plancheck":
                PlanCheck.Run(int.TryParse(args.ElementAtOrDefault(1), out var checkCount) ? checkCount : 5);
                break;

            // plan TypeName [depth]: a glyph type's match plan, calls expanded to the given depth.
            case "plan":
                PlanDump.Run(args[1], int.TryParse(args.ElementAtOrDefault(2), out var planDepth) ? planDepth : 1);
                break;

            // lower out-dir [every]: the corpus lowered to the rules IR, as rules.jsonl and a report of what stayed opaque.
            case "lower":
                Lower.Run(_cardDataGetter, args[1], int.TryParse(args.ElementAtOrDefault(2), out var lowerEvery) ? lowerEvery : 1);
                break;

            // playdiff triples.jsonl out.txt: whether two records of a card play alike (three rows a case: one record, the other, the card without the line).
            case "playdiff":
                PlayDiff.Run(args[1], args[2]);
                break;

            // lowerstay dir lines.tsv: reads the corpus once and stays, to lower it again in seconds after each build of the lowering rules.
            case "lowerstay":
                LowerStay.Run(_cardDataGetter, args[1], args[2]);
                break;

            // ordercheck [every] [out-file]: the pairs of glyphs of which only the names say who reads a text, where that changes what a card means. Exit code 1 if there are any.
            case "ordercheck":
                Environment.ExitCode = OrderCheck.Run(_cardDataGetter, int.TryParse(args.ElementAtOrDefault(1), out var orderEvery) ? orderEvery : 1, args.ElementAtOrDefault(2));
                break;

            // lowertext "text" [types]: one line of card text lowered to the rules IR, as indented JSON.
            case "lowertext":
                Lower.RunText(args[1], args.ElementAtOrDefault(2));
                break;

            // lowerlines in.tsv out.jsonl: rows (card, types, text) lowered by the grammar alone, without line overrides.
            case "lowerlines":
                Lower.RunLines(args[1], args[2]);
                break;

            // paraphrase in.tsv out.jsonl: line overrides from lines reworded in phrasing the grammar reads (card, types, text, paraphrase, note per row; several rows may word one line, the first that lowers kept).
            case "paraphrase":
                Paraphrase.Run(args[1], args[2]);
                break;

            // irsource in.jsonl out.txt: IR written as the C# a card-specific glyph states its meaning in (ICardSpecific.Means).
            case "irsource":
                IrSource.Run(args[1], args[2]);
                break;

            // trylines rules.jsonl overrides.jsonl[,more.jsonl] [out.jsonl]: overrides tried on a lowered corpus in seconds, each line's blockers printed; the cards touched written to out.
            case "trylines":
                TryLines.Run(args[1], args[2], args.ElementAtOrDefault(3));
                break;

            // overrides-todo rules.jsonl out.jsonl [count] [skip]: skeletons for the lines blocked only by card-specific literals, for hand-written IR overrides.
            case "overrides-todo":
                OverridesTodo.Run(args[1], args[2], int.TryParse(args.ElementAtOrDefault(3), out var todoCount) ? todoCount : 100, int.TryParse(args.ElementAtOrDefault(4), out var todoSkip) ? todoSkip : 0);
                break;

            // interpret rules.jsonl [out-dir]: what of the lowered corpus the engine's interpreter can execute, and the node kinds in the way.
            case "interpret":
                Interpret.Run(args[1], args.ElementAtOrDefault(2));
                break;

            // blocked-by rules.jsonl kind: the cards whose only blocker is that node kind (named as the interpret report names it), with the lines it blocks.
            case "blocked-by":
                Interpret.ListBlockedBy(args[1], args[2]);
                break;

            // reminders rules.jsonl [out.txt]: the abilities lowered from reminder text that the engine keeps as abilities of the card.
            case "reminders":
                Interpret.ListReminders(args[1], args.ElementAtOrDefault(2));
                break;

            // simulate rules.jsonl [games] [seed] [format]: random games of the corpus's executable cards (or, with a format such as premodern, of
            // its playable tournament decks from decks/, run from the repository root); exceptions and run-time skips.
            case "simulate":
                Simulate.Run(args[1], int.TryParse(args.ElementAtOrDefault(2), out var simulated) ? simulated : 200, int.TryParse(args.ElementAtOrDefault(3), out var simulateSeed) ? simulateSeed : 1, args.ElementAtOrDefault(4));
                break;

            // noopcheck rules.jsonl [decks=dsk] [games=200] [seed=1] [maxturns=60] [parallel=8] [show=60]: games of any legal choice at random with the decks of decks/<format>;
            // the actions that did nothing, the answers not kept, choices with nothing to choose, exceptions and games that don't end.
            case "noopcheck":
                NoopCheck.Run(args[1], args.Skip(2));
                break;

            // copycheck rules.jsonl [games] [seed]: random games of the corpus's executable cards, each copied at some action choices and the copies replayed through three more turns; any copy that plays differently from its original.
            case "copycheck":
                LookaheadCommands.CopyCheck(args[1], int.TryParse(args.ElementAtOrDefault(2), out var copyChecked) ? copyChecked : 100, int.TryParse(args.ElementAtOrDefault(3), out var copyCheckSeed) ? copyCheckSeed : 1);
                break;

            // lookahead-bench rules.jsonl [games] [seed]: how fast games are copied and copies played on (two-turn rollouts), single-threaded and in parallel.
            case "lookahead-bench":
                LookaheadCommands.Bench(args[1], int.TryParse(args.ElementAtOrDefault(2), out var benchGames) ? benchGames : 20, int.TryParse(args.ElementAtOrDefault(3), out var benchSeed) ? benchSeed : 1);
                break;

            // playouts rules.jsonl record=FILE.jsonl.gz [leaves=FILE.jsonl.gz] [decks=dsk] [games=1000] [study=2] [workers=1]: quick games in which every plan of a few decisions is played to the end, recorded for training.
            case "playouts":
                PlayoutCommands.Run(args[1], args.Skip(2));
                break;

            // strongplay rules.jsonl record=FILE.jsonl.gz leaf=C80.json judge=P96.json [ends=FILE endshare=0.1] [share=0.04] [deals=8] [cap=300] [workers=1]: the service bot's games, with every plan of a few decisions played on by search bots on both sides, recorded for training.
            case "strongplay":
                StrongCommands.Run(args[1], args.Skip(2));
                break;

            // evalcheck rules.jsonl [games=1000] [seed=1] [agent=heuristic] [coherent=1] [out=weights.json]: how well the board evaluation predicts the winners of corpus games, against simpler evaluators, each term left out, and weights fitted to half the games; out saves weights fitted to all of them.
            case "evalcheck":
                EvaluationCommands.Check(args[1], args.Skip(2));
                break;

            // vanilla out.jsonl: the card database's cards with no rules text, as rules records for the deck loader (decks/vanilla.jsonl).
            case "vanilla":
                VanillaCards.Write(GlobalSettings.Current, args[1]);
                break;

            // selfplay rules.jsonl out=folder [decks=dsk] [games=20] [seed=1]: the search bot with the duel service's settings against itself, each game a text file to read.
            case "selfplay":
                SelfPlayCommands.Run(args[1], args.Skip(2));
                break;

            // searchtrace rules.jsonl [decks=premodern] [seed=1] [maxturns=40]: one game of search against heuristic, printing each searched decision with its candidates.
            case "searchtrace":
                TraceCommands.SearchTrace(args[1], args.Skip(2));
                break;

            // deckcheck rules.jsonl decks: which tournament decklists (tools/fetch-decks.py) the engine can play, by format and archetype, and the cards keeping the most decks out.
            case "deckcheck":
                NetDecks.Check(args[1], args[2]);
                break;

            // arena rules.jsonl [a=search] [b=random] [pairs=20] [seed=1] [rollouts=48] [horizon=1] [combat=1] [maxturns=40]: agent A against agent B (random, heuristic, search, search-random) over corpus deck pairs, each pair played with decks and seats swapped.
            case "arena":
                ArenaCommands.Run(args[1], args.Skip(2));
                break;

            // compared FILE: what an arena's compare=FILE holds so far, setting by setting.
            // shorthand rules.jsonl [decks=dsk] [games=200] [seed=1] [show=40] [bot=search] [roles=1]: the bots' own idea of the rules in combat beside the engine's, over the positions of played games.
            case "shorthand":
                ShorthandCommand.Run(args[1], args.Skip(2));
                break;

            case "compared":
                foreach (var line in MTGEngine.Agents.Search.ComparedChoices.Summary(File.ReadLines(args[1])))
                    Console.WriteLine(line);
                break;

            // profilecheck rules.jsonl [decks=premodern]: each tournament deck's profile (what its cards do, and the kind of deck that makes it) beside its archetype.
            case "profilecheck":
                ProfileCommands.Check(args[1], args.Skip(2));
                break;

            // policycheck model.json examples.jsonl: the same of a learned player written by tools/model/policyexport.py, on the examples it wrote beside it.
            case "policycheck":
                ModelCheck.Policy(args[1], args[2]);
                return;

            // modelcheck model.json positions.jsonl: whether the engine reads a judge written by tools/model/export.py as it was trained (its examples are of that file), and how long an answer takes.
            case "modelcheck":
                ModelCheck.Run(args[1], args[2]);
                break;

            // evaltrain positions.jsonl [more.jsonl ...] [hidden=32] [out=model.json]: a learned evaluation (logistic, and a small network on PositionFeatures) against the standard features, on positions saved by evalcheck dump=.
            case "evaltrain":
                EvalTrainCommands.Run(args.Skip(1));
                break;

            // ladder rules.jsonl [file=bot-ladder.json] [a=search] [only=NAME]: the bot against the fixed opponents of bot-ladder.json, each result appended to bot-ladder-results.jsonl.
            case "ladder":
                LadderCommands.Run(args[1], args.Skip(2));
                break;

            // workers [update=1]: the bot workers' builds and jobs (MTGBotWorker); update=1 puts the idle ones on the current build.
            case "workers":
                ArenaWorkers.Status(args.Skip(1));
                break;

            // abilitycheck rules.jsonl [out.txt|-] [every] [card name|-] [policy]: each executable permanent's triggered and activated abilities run on a full board; what they skip at run time, which change nothing. With a card name, that card only, with the events of each run. A policy as castcheck's (frugal, ownside, theirno) sets how the board's players choose.
            case "abilitycheck":
                CastCheck.DefaultPolicy = args.ElementAtOrDefault(5);
                AbilityCheck.Run(args[1], args.ElementAtOrDefault(2) is "-" ? null : args.ElementAtOrDefault(2), int.TryParse(args.ElementAtOrDefault(3), out var abilityEvery) ? abilityEvery : 1, args.ElementAtOrDefault(4) is "-" ? null : args.ElementAtOrDefault(4));
                break;

            // castcheck rules.jsonl [out.txt|-] [lastmode|frugal|ownside|-] [card name|@file of names]: each executable card cast from the hand of a full board; what the engine offers to cast but then doesn't.
            // With "lastmode", the modal cards only, each choosing its last mode; "frugal" declines what's optional; "ownside" targets its own first.
            // zonecheck rules.jsonl [out.txt]: each executable card's abilities from the hand and the graveyard (cycling, channel, unearth, …) activated on castcheck's board; what threw, what changed nothing, amounts that differ from the text.
            case "zonecheck":
                ZoneCheck.Run(args[1], args.ElementAtOrDefault(2));
                break;

            case "castcheck":
                CastCheck.Run(args[1], args.ElementAtOrDefault(2) is "-" ? null : args.ElementAtOrDefault(2), args.ElementAtOrDefault(3) is "-" ? null : args.ElementAtOrDefault(3), args.ElementAtOrDefault(4));
                break;

            // sweep rules.jsonl [out.txt]: each executable card on castcheck's board; the text it shows linted, its modes offered, and empty answers to mandatory picks (Sweep).
            case "sweep":
                Sweep.Run(args[1], args.ElementAtOrDefault(2));
                break;

            // dump out-path [definition.json|-] [every]: every corpus line as the grammar tokenizes it, capture by capture, for diffing engines.
            case "dump":
                Dump.Run(_cardDataGetter, args[1], args.ElementAtOrDefault(2), int.TryParse(args.ElementAtOrDefault(3), out var dumpEvery) ? dumpEvery : 1);
                break;

            // expansion-def definition.json [count]: the expansion report for a grammar built from a workspace's definition.
            case "expansion-def":
                Expansion.Run(Glyphotype.StaticRegistry.GlyphGrammar.FromDefinition(Glyphotype.Definitions.GrammarDefinition.FromJson(File.ReadAllText(args[1]))), int.TryParse(args.ElementAtOrDefault(2), out var defCount) ? defCount : 15);
                break;

            // expansion [count]: the glyphs with the largest regexes, and the nested glyphs that make them so.
            case "expansion":
                Expansion.Run(int.TryParse(args.ElementAtOrDefault(1), out var count) ? count : 15);
                break;

            // regexes [path]: a fingerprint of every type's regex and bricks, for checking that a change to graph building builds the same.
            case "regexes":
                Fingerprint.Run(args.ElementAtOrDefault(1) ?? "regex-fingerprints.txt");
                break;

            default:
                PrintStructuralValidationErrors();
                break;
        }
    }

    /// <summary>
    /// Scores the MTG grammar against the card corpus (see <see cref="MdlScorer"/>): the sets <paramref name="volumes"/> names by set
    /// sequence - a range ("1-5") or a list ("1,3,7") - or every set when omitted.
    /// </summary>
    static void PrintMdlScore(string volumes)
    {
        var selection = volumes switch
        {
            null => VolumeSelection.All,
            _ when volumes.Split('-') is [var min, var max] => VolumeSelection.Range(int.Parse(min), int.Parse(max)),
            _ => VolumeSelection.Only(volumes.Split(',').Select(int.Parse).ToArray()),
        };

        // Tokenized directly rather than through CorpusAnalyzer, which also builds echo trees the score doesn't use.
        var documents = selection.GetDocumentsAsync(_cardDataGetter).GetAwaiter().GetResult()
            .AsParallel()
            .AsOrdered()
            .Select(x => new ProcessedDocument(x, GlyphGrammar.Default))
            .ToList();

        Console.Write(MdlScorer.Score(GlyphGrammar.Default, documents).ToReport());
    }

    static void PrintStructuralValidationErrors()
    {
        var errors = GlyphGrammar.Default.GetStructuralValidationErrors();

        if (errors.Count == 0)
        {
            Console.WriteLine("No structural validation errors found.");
            return;
        }

        Console.WriteLine($"{errors.Count} structural validation error(s):");

        foreach (var error in errors)
            Console.WriteLine($"- {error}");
    }
}