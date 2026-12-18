using System.Collections.Immutable;
using System.Text.RegularExpressions;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace ConsoleUtility;

/// <summary>
/// <c>sweep rules.jsonl [out.txt]</c>: each executable card on castcheck's board, cast from the hand and (a permanent) put
/// onto the battlefield, with three checks no game is needed for:
/// <list type="bullet">
/// <item>text: every action label, prompt and option the player would read, linted (a cost shown twice, an unbalanced quote,
/// an IR name or raw id leaking, an unnamed "(ability 3)", a word repeated);</item>
/// <item>modes: a modal spell whose modes aren't all offered on a board with targets for nearly everything;</item>
/// <item>short answers: the spell cast twice, once answering each pick the engine needs with the fewest it allows and once with
/// none at all; where the empty answer left a mandatory discard, sacrifice or move undone, the engine took "nothing" for an answer.</item>
/// </list>
/// </summary>
static class Sweep
{
    /// <summary>Answers as castcheck's frugal player, notes every decision's text, and with <c>Short</c> picks nothing where it may not.</summary>
    sealed class Recorder(bool shortAnswers) : IDecisionMaker
    {
        readonly CastCheck.EagerAgent _inner = new("frugal");
        public List<Decision> Seen { get; } = [];
        public int ShortAnswered { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            // A pick the engine needs (not a spell's or ability's targets, which can't be chosen as none at all).
            if (shortAnswers && decision is ChooseTargets { Min: > 0, Candidates.Count: > 0 } needed && !needed.Prompt.StartsWith("Choose a target", StringComparison.Ordinal)
                && !needed.Prompt.StartsWith("Choose targets", StringComparison.Ordinal) && !needed.Cancelable)
            {
                ShortAnswered++;
                return new DecisionResponse(Targets: []);
            }
            return _inner.Decide(state, decision);
        }
    }

    static readonly (string Why, Regex Pattern)[] _lints =
    [
        ("cost shown twice", new Regex(@"\[([+\-−]?[0-9xX]+)\]\s*:?\s*\[\1\]", RegexOptions.Compiled)),
        ("IR name", new Regex(@"\b(Sequence|Optional|Conditional|ObjectSelector|PlayerSelector|Reference|ChangeZone|KeywordAction|EffectLine|SpellAbility)\b|\$kind", RegexOptions.Compiled)),
        ("raw id", new Regex(@"(?<![{\w])#\d+\b", RegexOptions.Compiled)),
        ("unnamed ability", new Regex(@"\(ability \d+\)", RegexOptions.Compiled)),
        ("{this} left in", new Regex(@"\{this\}", RegexOptions.Compiled | RegexOptions.IgnoreCase)),
        ("word repeated", new Regex(@"\b(?!that\b|had\b|is\b)([a-z]{2,}) \1\b", RegexOptions.Compiled | RegexOptions.IgnoreCase)),
        ("stray punctuation", new Regex(@"\s[.,:;]|\.\.(?!\.)|,,|:\s*:", RegexOptions.Compiled)),
        ("double space", new Regex(@"\S  +\S", RegexOptions.Compiled)),
    ];

    static IEnumerable<string> Lint(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            yield return "empty";
            yield break;
        }
        foreach (var (why, pattern) in _lints)
            if (pattern.IsMatch(text))
                yield return why;
        if (text.Count(c => c == '"') % 2 == 1)
            yield return "unbalanced quote";
    }

    /// <summary>The kinds of event whose going missing under a short answer means something mandatory was left undone.</summary>
    static readonly string[] _mandatory = [nameof(Discarded), nameof(Sacrificed), nameof(ZoneMoved), nameof(CountersChanged), nameof(DamageDealt), nameof(LifeChanged), nameof(Tapped)];

    public static void Run(string rulesPath, string outPath)
    {
        var cards = File.ReadLines(rulesPath)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(IrJson.Deserialize<CardRules>)
            .Where(card => card.AllLines.All(line => line.EngineClosed && !line.Abilities.SelectMany(InterpreterSupport.Unsupported).Any()))
            .Select(CardDefinition.From)
            .Where(x => x.Types.Count > 0)
            .ToList();

        // What each lint found: why → (text, cards).
        var texts = new Dictionary<string, Dictionary<string, List<string>>>();
        void Note(string why, string text, string card)
        {
            if (!texts.TryGetValue(why, out var byText))
                texts[why] = byText = [];
            if (!byText.TryGetValue(text, out var names))
                byText[text] = names = [];
            if (!names.Contains(card))
                names.Add(card);
        }
        void LintAll(string card, string text)
        {
            foreach (var why in Lint(text))
                Note(why, text, card);
        }
        void LintDecisions(string card, IEnumerable<Decision> seen)
        {
            foreach (var decision in seen)
            {
                LintAll(card, decision.Prompt);
                if (decision is ChooseOne one)
                    foreach (var option in one.Options)
                        LintAll(card, option);
            }
        }

        List<string> modesMissing = [], shortSkipped = [], threw = [];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var n = 0; n < cards.Count; n++)
        {
            var card = cards[n];
            if (n % 1000 == 0)
                Console.Error.WriteLine($"{n:N0} cards, {clock.Elapsed.TotalSeconds:F0}s");
            try
            {
                // On the battlefield: the abilities it offers, by their labels.
                if (card.IsPermanentCard)
                {
                    var recorder = new Recorder(false);
                    var (game, put) = CastCheck.Board(agents: [recorder, new CastCheck.EagerAgent("frugal")]);
                    var id = put(card, 0, Zone.Battlefield);
                    Ready(game);
                    if (card.Types.Contains("Planeswalker"))
                        game.Emit(new CountersChanged(id, "Loyalty", 10));
                    foreach (var activate in game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().Where(x => x.Source == id))
                        LintAll(card.Name, activate.Text);
                    LintDecisions(card.Name, recorder.Seen);
                }
                if (card.IsLand)
                    continue;

                // Cast from the hand, answered properly, then with nothing where a pick is needed.
                var (full, fullRecorder) = Cast(card, shortAnswers: false);
                if (full is null)
                    continue;
                LintDecisions(card.Name, fullRecorder.Seen);
                // (Only modes that target nothing are owed on any board: one that counters a spell or returns a card from a
                // graveyard has nothing to target here.)
                if (ModalCount(card) is { } modes && fullRecorder.Seen.OfType<ChooseOne>().Where(x => x.Prompt.StartsWith("Choose a mode", StringComparison.Ordinal)).Select(x => x.Options.Count(o => o != "None")).DefaultIfEmpty(0).Max() is var offered
                    && offered > 0 && offered < modes.Untargeted)
                    modesMissing.Add($"{card.Name}: {offered} of {modes.All} modes offered, {modes.Untargeted} targeting nothing");

                var (scant, scantRecorder) = Cast(card, shortAnswers: true);
                if (scant is not null && scantRecorder.ShortAnswered > 0)
                {
                    var lost = _mandatory.Where(kind => Count(full, kind) > Count(scant, kind)).ToList();
                    if (lost.Count > 0)
                        shortSkipped.Add($"{card.Name}: with nothing picked, fewer {string.Join(", ", lost)} ({string.Join("; ", scantRecorder.Seen.OfType<ChooseTargets>().Where(x => x.Min > 0).Select(x => x.Prompt).Distinct().Take(3))})");
                }
            }
            catch (Exception ex)
            {
                threw.Add($"{card.Name}: {ex.GetType().Name}: {ex.Message.Split('\n')[0]}");
            }
        }

        var lines = new List<string>
        {
            $"{cards.Count:N0} executable cards swept in {clock.Elapsed.TotalSeconds:F0}s: {texts.Values.Sum(x => x.Count):N0} texts linted wrong ({texts.Values.SelectMany(x => x.Values.SelectMany(v => v)).Distinct().Count():N0} cards), {modesMissing.Count:N0} modal spells with modes never offered, {shortSkipped.Count:N0} cards where an empty answer skipped something mandatory, {threw.Count:N0} threw",
            "",
        };
        foreach (var (why, byText) in texts.OrderByDescending(x => x.Value.Count))
        {
            lines.Add($"Text: {why} ({byText.Count:N0}):");
            foreach (var (text, names) in byText.OrderByDescending(x => x.Value.Count).Take(60))
                lines.Add($"  {names.Count,4}  {text}    [{string.Join("; ", names.Take(4))}{(names.Count > 4 ? "; …" : "")}]");
            lines.Add("");
        }
        lines.Add($"Modes never offered ({modesMissing.Count:N0}):");
        lines.AddRange(modesMissing.Select(x => "  " + x));
        lines.Add("");
        lines.Add($"An empty answer skipped something mandatory ({shortSkipped.Count:N0}):");
        lines.AddRange(shortSkipped.Select(x => "  " + x));
        lines.Add("");
        lines.Add($"Threw ({threw.Count:N0}):");
        lines.AddRange(threw.Select(x => "  " + x));
        if (outPath is null)
            lines.ForEach(Console.WriteLine);
        else
            File.WriteAllLines(outPath, lines);
    }

    static void Ready(Game game)
    {
        game.Emit(new SummoningSicknessCleared(new PlayerId(0)));
        game.Emit(new SummoningSicknessCleared(new PlayerId(1)));
        game.Emit(new TurnBegan(2, new PlayerId(0)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
    }

    /// <summary>The card cast from the hand of a fresh board and resolved; null if it isn't offered or doesn't reach the stack.</summary>
    static (Game Game, Recorder Recorder) Cast(CardDefinition card, bool shortAnswers)
    {
        var recorder = new Recorder(shortAnswers);
        var (game, put) = CastCheck.Board(agents: [recorder, new CastCheck.EagerAgent("frugal")]);
        var id = put(card, 0, Zone.Hand);
        Ready(game);
        var offer = game.LegalActions(new PlayerId(0)).OfType<CastSpell>().FirstOrDefault(x => x.Card == id && x.Alternative == -1);
        if (offer is null)
            return (null, recorder);
        var before = game.Log.Count;
        game.Take(offer, new PlayerId(0));
        if (!game.Log.Skip(before).OfType<SpellCast>().Any(x => x.Item.Spell == id))
            return (null, recorder);
        game.ResolveStack();
        return (game, recorder);
    }

    static int Count(Game game, string kind) => game.Log.Count(x => x.GetType().Name == kind);

    /// <summary>How many modes a modal spell has, where it has one modal effect.</summary>
    static (int All, int Untargeted)? ModalCount(CardDefinition card)
    {
        var modals = card.SpellEffects.OfType<ModalEffect>().ToList();
        static bool Targets(IrNode mode) => MTGRulesIR.Lowering.NodeWalker.Nodes(mode).Any(x => x is ObjectSelector { Quantifier: Quantifier.Target } or PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent });
        return modals is [var modal] ? (modal.Modes.Count, modal.Modes.Count(m => !Targets(m))) : null;
    }
}
