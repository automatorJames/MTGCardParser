using System.Collections.Concurrent;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Hand-written IR for lines the grammar matches only with a card-specific literal (see <c>ICardSpecific</c>): the
/// lowering replaces such a line's abilities with the override's, keyed by card name and line text, so the
/// closure check and the engine see the same records a rule would have produced. Overrides live in
/// <c>Overrides/*.jsonl</c> beside the binaries, one <see cref="LineOverride"/> per line.
/// </summary>
public sealed class LineOverrides
{
    readonly Dictionary<(string Card, string Text), LineOverride> _byLine = [];

    public static readonly LineOverrides Empty = new();

    static readonly Lazy<LineOverrides> _default = new(() => Load(Path.Combine(AppContext.BaseDirectory, "Overrides")));

    /// <summary>The overrides shipped with the lowering: every <c>*.jsonl</c> under <c>Overrides</c> beside the binaries.</summary>
    public static LineOverrides Default => _default.Value;

    public int Count => _byLine.Count;

    public IEnumerable<LineOverride> All => _byLine.Values;

    public static LineOverrides Load(string directory)
    {
        var overrides = new LineOverrides();
        if (!Directory.Exists(directory))
            return overrides;
        // Batches in the order they were written, so a later batch's line wins: "-101" after "-31", the unnumbered file last.
        foreach (var path in Directory.EnumerateFiles(directory, "*.jsonl").OrderBy(BatchOf).ThenBy(x => x, StringComparer.Ordinal))
            foreach (var line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("//"))
                    continue;
                overrides.Add(IrJson.Deserialize<LineOverride>(line));
            }
        return overrides;
    }

    /// <summary>The batch number in a file's name ("line-overrides-31.jsonl" is 31); past every batch for a file without one.</summary>
    static int BatchOf(string path) =>
        int.TryParse(Path.GetFileNameWithoutExtension(path).Split('-')[^1], out var batch) ? batch : int.MaxValue;

    public void Add(LineOverride item) =>
        _byLine[KeyOf(item.Card, item.Text)] = item;

    /// <summary>The override for <paramref name="card"/>'s line reading <paramref name="text"/>, if one is written.</summary>
    public bool TryGet(string card, string text, out LineOverride found) =>
        _byLine.TryGetValue(KeyOf(card, text), out found);

    static (string, string) KeyOf(string card, string text) =>
        ((card ?? "").Trim().ToLowerInvariant(), Normalize(text));

    // (Without square brackets: a cleave card's words in them are read, and the brackets aren't.)
    static string Normalize(string text) =>
        string.Join(' ', (text ?? "").Replace("[", "").Replace("]", "").Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>One overridden line: the card, the line's text as the corpus has it, the abilities it lowers to, and a note on why the grammar's literal was replaced by hand.</summary>
public sealed record LineOverride(string Card, string Text, IReadOnlyList<Ability> Abilities, string Note = null);
