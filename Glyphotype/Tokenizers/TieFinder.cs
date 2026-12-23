using System.Collections.Concurrent;

namespace Glyphotype.Tokenizers;

/// <summary>Two glyphs that fit the same text, of which only the names say which reads it: <paramref name="Taken"/>, today, rather than <paramref name="Other"/>.</summary>
public sealed record Tie(Type Taken, Type Other);

/// <summary>
/// Finds the texts two glyphs of the same <see cref="TokenizationPlace"/> fit while no <see cref="YieldsToAttribute"/> says which reads
/// them. That is harmless where both come to the same, which only whoever knows what the glyphs mean can tell: so
/// <see cref="Otherwise"/> gives the grammar as it would read with the other of the two, to compare.
/// </summary>
public sealed class TieFinder(GlyphGrammar grammar)
{
    readonly ConcurrentDictionary<(string Text, int Index, Type Scope, bool Dependents, bool Whole), List<Tie>> _ties = new();

    /// <summary>The ties in how <paramref name="line"/> is read: at each clause, at what fills each open slot, and where a slot's text was cut short for what stands at its start.</summary>
    public IReadOnlySet<Tie> Find(ProcessedLine line)
    {
        var ties = new HashSet<Tie>();

        void Slots(CaptureTrace trace)
        {
            foreach (var child in trace.EffectiveChildren)
            {
                if (child.SourceNode is DynamicGlyphNode slot && child.ClrValue is DynamicGlyph)
                    ties.UnionWith(At(child.CaptureValue, 0, slot.FilterType, !slot.FillerStandsAlone, whole: true));

                Slots(child);
            }
        }

        foreach (var root in line.MatchedCaptureTraceRoots)
        {
            ties.UnionWith(At(root.CaptureContext.SourceText, root.Index, null, false, whole: true));
            Slots(root);
        }

        foreach (var attempt in line.TokenizationTrace?.Attempts.Where(x => !x.RequireWholeClauses) ?? [])
            ties.UnionWith(At(attempt.Text, attempt.Index, attempt.ScopeToType, attempt.IncludeDependentTypes, whole: false));

        return ties;
    }

    List<Tie> At(string text, int index, Type scope, bool dependents, bool whole) =>
        _ties.GetOrAdd((text, index, scope, dependents, whole), x => grammar.Tokenizer.TiesAt(x.Text, x.Index, x.Scope, x.Dependents, x.Whole, grammar.Order).ToList());

    /// <summary>The same grammar, but that <paramref name="tie"/>'s other glyph reads what both fit.</summary>
    public GlyphGrammar Otherwise(Tie tie) => grammar.With(tie);

    /// <summary><paramref name="document"/> as <paramref name="otherwise"/> reads it, the grammar <see cref="Otherwise(Tie)"/> gave for <paramref name="tie"/>: only the lines that <paramref name="tie"/>'s taken glyph has a part in are read again.</summary>
    public static ProcessedDocument Reread(ProcessedDocument document, GlyphGrammar otherwise, Tie tie) =>
        document.Retokenize(otherwise, line => line.TokenizationTrace?.MatchedTypes.Contains(tie.Taken) ?? true);
}
