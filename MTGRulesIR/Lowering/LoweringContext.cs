namespace MTGRulesIR.Lowering;

/// <summary>
/// What one line's lowering knows beyond the glyph in hand: the document and line, the subject of the clause being
/// lowered (so a predicate like "draws three cards" knows who draws), the bindings given to selectors that introduce
/// referents, and the capture traces behind the hydrated objects - which is where a nested glyph's own text, and the
/// glyph an antecedent was captured inside, come from.
/// </summary>
public sealed class LoweringContext
{
    public IDocument Document { get; }
    public ProcessedLine Line { get; }

    /// <summary>The card's types ("Creature", "Instant", "Artifact,Creature"), which decide what frame an effect-shaped line is.</summary>
    public string Types { get; }

    /// <summary>The subject of the clause being lowered - "target player" in "target player draws three cards" - or null in an imperative.</summary>
    public Selector Subject { get; set; }

    /// <summary>The last clause lowered that had a subject, and that subject as lowered: for what goes on about it ("…, then draws two cards").</summary>
    public (object Clause, Selector Subject) LastClause { get; set; }

    /// <summary>How many back-references on the line the lowering could not bind to a lowered selector.</summary>
    public int UnboundReferences { get; private set; }

    readonly Dictionary<object, string> _bindings = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<IrNode, Glyphotype.Lowering.SourceSpan> _origins = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<object, CaptureTrace> _traces = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<object, object> _enclosingByValue = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<CaptureTrace, object> _enclosingByTrace = [];

    public LoweringContext(IDocument document, ProcessedLine line)
    {
        Document = document;
        Line = line;
        Types = (document as MTGGlyphs.Data.Card)?.Types ?? "";

        foreach (var glyph in line.Glyphs.OfType<Glyph>())
            Index(glyph.CaptureContext.RootCaptureTrace, null);
    }

    /// <summary>
    /// Records every capture of the line: the trace each hydrated object came from (first occurrence wins), and the
    /// nearest glyph enclosing each capture - looking through one-ofs, wrappers and dynamics, which hold their
    /// contents rather than own them.
    /// </summary>
    void Index(CaptureTrace trace, object enclosing)
    {
        var value = trace.ClrValue;

        if (value is not null)
        {
            _traces.TryAdd(value, trace);
            _enclosingByValue.TryAdd(value, enclosing);
        }

        _enclosingByTrace.TryAdd(trace, enclosing);

        var inner = value is Glyph glyph && !Lowerer.IsTransparent(glyph.GetType()) && glyph is not BackReference ? glyph : enclosing;

        foreach (var child in trace.EffectiveChildren.SelectMany(x => x))
            Index(child, inner);
    }

    /// <summary>Where each lowered node came from in the line's text, for the nodes whose source is known (see <see cref="Record"/>).</summary>
    public IReadOnlyDictionary<IrNode, Glyphotype.Lowering.SourceSpan> Origins => _origins;

    /// <summary>Records that <paramref name="node"/> was lowered from <paramref name="value"/>, a glyph captured on this line - the first source wins, since a node is lowered once and then only wrapped.</summary>
    public void Record(IrNode node, object value)
    {
        if (node is not null && value is not null && _traces.TryGetValue(value, out var trace) && !_origins.ContainsKey(node))
            _origins[node] = new(trace.Index, trace.Length);
    }

    readonly Dictionary<string, string> _otherWords = [];

    /// <summary>Notes a clause the lowering came to that says how it can be read (<see cref="G.ICardSpecific.Reads"/>): by its text, as a clause nested in another glyph isn't always among this line's captures.</summary>
    public void SayOtherwise(G.ICardSpecific glyph) => _otherWords[TextOf(glyph)] = glyph.Reads;

    /// <summary>The line's text with those clauses in the other words; null when there are none.</summary>
    public string Reworded()
    {
        var text = Line.SourceText?.FormattedText;
        var reworded = _otherWords.OrderByDescending(x => x.Key.Length).Aggregate(text, (said, x) => said?.Replace(x.Key, x.Value));
        return reworded == text ? null : reworded;
    }

    /// <summary>Whether <paramref name="glyph"/>, a glyph or a stretch of unmatched text at the top of this line, was captured inside parentheses - reminder text.</summary>
    public bool InParentheses(CaptureUnit glyph)
    {
        var text = Line.SourceText?.FormattedText;
        var trace = glyph.CaptureContext?.RootCaptureTrace;
        if (text is null || trace is null)
            return false;
        var index = trace.Index;
        if (index < 0 || index > text.Length || trace.CaptureValue is { Length: > 0 } captured && string.CompareOrdinal(text, index, captured, 0, captured.Length) != 0)
            index = trace.CaptureValue is { Length: > 0 } value ? text.IndexOf(value, StringComparison.Ordinal) : -1;
        if (index < 0)
            return false;
        var depth = 0;
        for (var i = 0; i < index; i++)
            depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
        return depth > 0;
    }

    /// <summary>The line's text before <paramref name="value"/>'s capture, when it was captured on this line; else null.</summary>
    public string TextBefore(object value) =>
        value is not null && _traces.TryGetValue(value, out var trace) && Line.SourceText?.FormattedText is { } text && trace.Index >= 0 && trace.Index <= text.Length
            ? text[..trace.Index]
            : null;

    /// <summary>The text <paramref name="value"/> was captured from, when it was captured on this line; else its name.</summary>
    public string TextOf(object value) =>
        value switch
        {
            null => null,
            _ when _traces.TryGetValue(value, out var trace) => trace.CaptureValue,
            CaptureUnit unit => unit.CaptureValue,
            Enum member => member.ToString(),
            _ => value.ToString(),
        };

    /// <summary>The binding of <paramref name="glyph"/>, a selector-producing glyph that introduces a referent - "#1", "#2", … in order of binding.</summary>
    public string Bind(object glyph)
    {
        if (!_bindings.TryGetValue(glyph, out var id))
            _bindings[glyph] = id = $"#{_bindings.Count + 1}";

        return id;
    }

    /// <summary>
    /// <paramref name="reference"/> as a selector: the card itself when it refers to the document, else a
    /// <see cref="Model.Reference"/> to the binding of the selector that introduced its antecedent - or to nothing,
    /// when that selector wasn't lowered or the grammar left the reference unresolved.
    /// </summary>
    public Selector Reference(BackReference reference)
    {
        var text = TextOf(reference);
        var antecedent = reference.Antecedent;

        if (antecedent is null)
        {
            UnboundReferences++;
            return new Reference(null, text);
        }

        if (antecedent.IsSelf)
            return new Self();

        var owner = OwnerOf(antecedent);

        if (owner is This or G.ThisCreature or G.ThisSpell or G.ShortName or G.ShortNameSubject or G.ShortNameObject or G.PossessedShortName)
            return new Self();

        if (owner is not null && _bindings.TryGetValue(owner, out var id))
            return new Reference(id, text, antecedent.Text);

        UnboundReferences++;
        return new Reference(null, text, antecedent.Text);
    }

    /// <summary>The glyph that introduced <paramref name="antecedent"/>: the capture itself when its type is the referent, else the glyph the referent property belongs to.</summary>
    object OwnerOf(ReferentCapture antecedent)
    {
        if (antecedent.Value is Glyph glyph && glyph.GetType().IsDefined(typeof(ReferentAttribute)))
            return glyph;

        if (antecedent.Value is not null && _enclosingByValue.TryGetValue(antecedent.Value, out var byValue))
            return byValue;

        if (antecedent.Trace is not null && _enclosingByTrace.TryGetValue(antecedent.Trace, out var byTrace))
            return byTrace;

        return null;
    }
}
