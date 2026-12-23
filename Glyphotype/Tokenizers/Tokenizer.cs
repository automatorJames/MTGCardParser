using System.Collections.Concurrent;

namespace Glyphotype.Tokenizers;

public class Tokenizer
{
    private readonly List<Type> _orderedTopLevelTypes;
    private readonly List<Type> _dependentTypes;
    readonly FitChooser _chooser;

    /// <summary>The types one <see cref="Tokenize"/> call tries, as their graphs in the order tried.</summary>
    sealed record CandidateSet(RegexGraph[] Graphs);

    /// <summary>
    /// <see cref="CandidateSet"/>s by (scope type, dependents included?) - the only inputs they depend on, and a
    /// handful of distinct combinations in practice. Resolved once rather than per call: every line of a corpus
    /// is a call, and resolving the set (filtering types, looking up graphs) would otherwise cost more than
    /// tokenizing the line.
    /// </summary>
    readonly ConcurrentDictionary<(Type ScopeToType, bool IncludeDependentTypes), CandidateSet> _candidateSets = new();

    public Tokenizer(List<Type> orderedTopLevelTypes, List<Type> dependentTypes)
        : this(orderedTopLevelTypes, dependentTypes, null)
    {
    }

    /// <param name="chooser">Picks among all the types that fit a place, where null takes the first that does.</param>
    internal Tokenizer(List<Type> orderedTopLevelTypes, List<Type> dependentTypes, FitChooser chooser)
    {
        _chooser = chooser;
        _orderedTopLevelTypes = orderedTopLevelTypes;
        _dependentTypes = dependentTypes;
    }

    /// <summary>
    /// Tokenizes <paramref name="sourceText"/> clause by clause: a type matches only at a clause's start, and only by
    /// consuming that clause whole (or several, if it declares a clause break of its own - see
    /// <see cref="RegexGraph.SpansClauses"/>). A clause nothing consumes whole is unmatched text, so an
    /// incompletely-modeled clause shows as such rather than hiding behind a match of part of it.
    /// </summary>
    /// <param name="allowPartialClauseMatches">
    /// Lifts the whole-clause rule for this one call, so a type may start anywhere and end at any word boundary.
    /// Only for callers that aren't tokenizing a line at all but resolving an already-matched sub-capture - see
    /// <see cref="DynamicGlyphNode.TryHydrate"/> - where "consume the whole clause" is both meaningless
    /// (the capture is a fragment of one clause, not a clause) and actively harmful (that resolution
    /// depends on being handed the shorter prefix a whole-clause rule would reject outright).
    /// </param>
    public List<CaptureUnit> Tokenize(
        string sourceText,
        int? scopeStart = null, int?
        scopeEnd = null,
        Type scopeToType = null,
        bool includeDependentTypes = false,
        bool allowPartialClauseMatches = false)
    {
        if (string.IsNullOrEmpty(sourceText))
            throw new Exception("Source text may not be null or empty");

        var tokens = new List<CaptureUnit>();
        int currentIndex = scopeStart ?? 0;
        int endIndex = scopeEnd ?? sourceText.Length;
        int unmatchedStartIndex = -1;

        // Held to the whole-clause rule, a type is only a candidate at a clause's own start and has to consume
        // that clause whole, gated by the clause bookkeeping maintained across the loop below.
        bool requireWholeClauses = !allowPartialClauseMatches;

        var candidates = GetCandidateSet(scopeToType, includeDependentTypes);

        int clauseStartIndex = currentIndex;
        int clauseEndIndex = FindClauseEnd(sourceText, clauseStartIndex, endIndex);

        while (currentIndex < endIndex)
        {
            // Open the next clause once the cursor has moved past this one's terminating period.
            // Strictly greater, not >=: landing exactly on the period means the period itself is still
            // unconsumed, and it's no more the start of the next clause than it is part of this one.
            if (currentIndex > clauseEndIndex)
            {
                clauseStartIndex = currentIndex;
                clauseEndIndex = FindClauseEnd(sourceText, currentIndex, endIndex);
            }

            bool matched = false;
            bool atClauseStart = currentIndex == clauseStartIndex;

            // Held to the whole-clause rule, no type is offered a match partway through a clause (see below).
            if (!requireWholeClauses || atClauseStart)
                TokenizationTrace.NoteAttempt(sourceText, currentIndex, endIndex, clauseEndIndex, requireWholeClauses, scopeToType, includeDependentTypes);

            var graphs = candidates.Graphs;

            if (_chooser is not null)
                graphs = requireWholeClauses && !atClauseStart ? [] : ChosenGraph(graphs, sourceText, currentIndex, endIndex, clauseEndIndex, requireWholeClauses);

            foreach (var rootNode in graphs)
            {
                // Can't match here at all, so skip it without paying for a regex call (see StartCharSet).
                if (!rootNode.StartChars.CanStartWith(sourceText[currentIndex]))
                    continue;

                // A whole-clause candidate that isn't sitting at a clause's start can't satisfy the
                // requirement no matter what it would match, so don't pay for the match at all.
                if (requireWholeClauses && !atClauseStart)
                    continue;

                // The rule is "cover a whole number of clauses, at least one" - so a type is offered each
                // successive clause boundary as a candidate end, shortest first, and must fill whichever
                // one it takes. Only a type that declares a clause break of its own (SpansClauses) is
                // offered more than the first: everything else is capped at one clause, which is what
                // stops a greedy wildcard from swallowing clauses it never said it wanted. With the rule lifted,
                // a type skips all this and runs against the full scope, where it may end partway through.
                foreach (var candidateEnd in GetCandidateEnds(sourceText, currentIndex, endIndex, clauseEndIndex, requireWholeClauses, rootNode.SpansClauses))
                {
                    if (!rootNode.TryMatch(sourceText, currentIndex, candidateEnd, out var token, requireWholeClauses, tokenizer: this))
                        continue;

                    // --- COMMIT PHASE ---
                    FlushUnmatched(sourceText, tokens, ref unmatchedStartIndex, currentIndex);

                    tokens.Add(token);

                    // Advance by the length of the matched token
                    // Assuming Glyph contains the length or the raw text
                    currentIndex += token.CaptureValue.Length;

                    // Step past the whitespace separating this token from whatever follows, just as after a
                    // ClauseBreak - otherwise an unmatched remainder would open with that space (and a space
                    // between two consecutive tokens would be flushed as unmatched text of its own).
                    while (currentIndex < endIndex && sourceText[currentIndex] == ' ')
                        currentIndex++;

                    unmatchedStartIndex = -1;
                    matched = true;
                    break;
                }

                if (matched)
                    break;
            }

            if (!matched)
            {
                // Nothing matched here because the cursor is sitting on a clause-separating period. That
                // period is modeled punctuation, not text still awaiting a Glyph, so it gets a token of its
                // own rather than being folded into the surrounding unmatched span - see ClauseBreak.
                if (currentIndex == clauseEndIndex && currentIndex < endIndex && sourceText[currentIndex] == ClauseBreak.Period)
                {
                    FlushUnmatched(sourceText, tokens, ref unmatchedStartIndex, currentIndex);

                    // A closing parenthesis, bracket or quote straight after the period ends the same clause the period
                    // does ("the dog sleeps (the cat eats fish.)"), so it belongs to the break.
                    int breakLength = ClauseBreak.LengthAt(sourceText, currentIndex, endIndex);

                    tokens.Add(new ClauseBreak(sourceText, currentIndex, breakLength));

                    // Step past the break and the whitespace trailing it, so the next clause opens on its
                    // first real character rather than on a space that would read as unmatched text.
                    currentIndex += breakLength;

                    while (currentIndex < endIndex && sourceText[currentIndex] == ' ')
                        currentIndex++;

                    continue;
                }

                if (unmatchedStartIndex == -1)
                    unmatchedStartIndex = currentIndex;

                // Held to the whole-clause rule, nothing can match before this clause ends, so skip the rest
                // of it in one step rather than ratcheting a word at a time. Purely an optimization: that span
                // is unmatched either way and gets flushed as the very same single UnmatchedString.
                bool skipRestOfClause = requireWholeClauses
                    && !atClauseStart
                    && currentIndex < clauseEndIndex;

                if (skipRestOfClause)
                {
                    currentIndex = clauseEndIndex;
                    continue;
                }

                // Ratchet logic: skip to the next space
                int nextSpaceIndex = sourceText.IndexOf(' ', currentIndex);

                if (nextSpaceIndex == -1 || nextSpaceIndex >= endIndex)
                    currentIndex = endIndex;
                else
                    currentIndex = nextSpaceIndex + 1;

                // ...but never past this clause's terminating period. A period is a hard delimiter, so
                // stopping on it is what keeps the run of unmatched text this ratchet is accumulating from
                // spanning one - the next pass then emits it as its own ClauseBreak. Without this, whether
                // a period became a token or got swallowed into unmatched text would depend on the
                // accident of whether the preceding clause happened to match.
                if (currentIndex > clauseEndIndex && clauseEndIndex < endIndex)
                    currentIndex = clauseEndIndex;
            }
        }

        FlushUnmatched(sourceText, tokens, ref unmatchedStartIndex, endIndex);

        return tokens;
    }

    /// <summary>What resolving a dynamic slot's text came to (see <see cref="ResolveDynamic"/>): the type that resolved all of it, else the type of the first glyph at its start, else neither - and what finding out tried.</summary>
    sealed record DynamicResolution(Type WholeType, Type FirstType, TokenizationTrace Trace);

    readonly ConcurrentDictionary<(string Text, Type ScopeToType, bool StandsAlone), DynamicResolution> _dynamicResolutions = new();

    /// <summary>
    /// The glyph a <see cref="DynamicGlyph"/>'s captured text resolves to: the one glyph that matches all of
    /// <paramref name="text"/> under the whole-clause rule - otherwise whichever glyph the tokenizer tries first would
    /// win, even one matching only a prefix ("the dog" of "the dog sleeps") - else, with the rule lifted (the text
    /// is a fragment carved out of a clause, not a clause), the first glyph at its start, whose length the caller
    /// narrows the enclosing match to; else null, for text opening with something no glyph matches. Only the first
    /// glyph of a partial tokenization is ever read, so only that is found (see <see cref="MatchFirstGlyph"/>).
    /// <para>
    /// Memoized by text and <paramref name="scopeToType"/>: a tokenizer belongs to one grammar, under which the same
    /// text resolves the same way every time, and a templated corpus repeats its slot texts thousands of times over.
    /// On a hit only the resolving type's own match is made again, and what the first resolution tried is replayed
    /// into the trace recording now (see <see cref="TokenizationTrace.Replay"/>), so a line's trace says the same
    /// whether its slots were resolved afresh or from memory.
    /// </para>
    /// </summary>
    /// <param name="standsAlone">Only a glyph that needs no other around it, matching all of the text (see <see cref="TokenizationOrderAttribute.LastResort"/>).</param>
    public Glyph ResolveDynamic(string text, Type scopeToType = null, bool standsAlone = false)
    {
        scopeToType ??= typeof(Glyph);
        var key = (text, scopeToType, standsAlone);

        if (_dynamicResolutions.TryGetValue(key, out var known))
        {
            TokenizationTrace.Replay(known.Trace);

            if (known.WholeType is null && known.FirstType is null)
                return null;

            var whole = known.WholeType is not null;

            if (GlyphTypeCache.GetRegexGraph(whole ? known.WholeType : known.FirstType).TryMatch(text, 0, text.Length, out var again, mustConsumeWholeScope: whole, tokenizer: this))
                return again;

            // Not expected: the grammar resolved this text differently before. Resolve it afresh, below.
        }

        Glyph wholeGlyph = null, firstGlyph = null;

        var trace = TokenizationTrace.Capture(() =>
        {
            if (Tokenize(text, scopeToType: scopeToType, includeDependentTypes: !standsAlone) is [Glyph only] && only.CaptureValue.Length == text.Length)
                wholeGlyph = only;
            else if (!standsAlone)
                firstGlyph = MatchFirstGlyph(text, scopeToType, includeDependentTypes: true);
        });

        _dynamicResolutions[key] = new(wholeGlyph?.Type, firstGlyph?.Type, trace);
        return wholeGlyph ?? firstGlyph;
    }

    /// <summary>
    /// The first glyph a partial tokenization of <paramref name="sourceText"/> would open with - the first candidate
    /// to match at its start, ending anywhere - or null where it would open with unmatched text. Exactly the first
    /// token of <c>Tokenize(sourceText, allowPartialClauseMatches: true)</c>, without tokenizing the rest.
    /// </summary>
    public Glyph MatchFirstGlyph(string sourceText, Type scopeToType = null, bool includeDependentTypes = false)
    {
        if (string.IsNullOrEmpty(sourceText))
            throw new Exception("Source text may not be null or empty");

        var candidates = GetCandidateSet(scopeToType, includeDependentTypes);
        int endIndex = sourceText.Length;

        TokenizationTrace.NoteAttempt(sourceText, 0, endIndex, FindClauseEnd(sourceText, 0, endIndex), requireWholeClauses: false, scopeToType, includeDependentTypes);

        var graphs = _chooser is null ? candidates.Graphs
            : ChosenGraph(candidates.Graphs, sourceText, 0, endIndex, FindClauseEnd(sourceText, 0, endIndex), requireWholeClauses: false);

        foreach (var rootNode in graphs)
        {
            if (!rootNode.StartChars.CanStartWith(sourceText[0]))
                continue;

            if (rootNode.TryMatch(sourceText, 0, endIndex, out var token, mustConsumeWholeScope: false, tokenizer: this))
                return token;
        }

        return null;
    }

    /// <summary>The one graph the chooser takes of those that fit at <paramref name="index"/>, or none. It is matched again by the caller.</summary>
    RegexGraph[] ChosenGraph(RegexGraph[] graphs, string sourceText, int index, int endIndex, int clauseEndIndex, bool requireWholeClauses)
    {
        var fits = FitsAt(graphs, sourceText, index, endIndex, clauseEndIndex, requireWholeClauses, _chooser);
        return fits.Count == 0 ? [] : [fits.Count == 1 ? fits[0].Graph : _chooser.Choose(fits).Graph];
    }

    /// <summary>
    /// Every one of <paramref name="graphs"/> that fits at <paramref name="index"/>, in the order given, each with the match the
    /// tokenizer would take from it (its shortest number of clauses). With <paramref name="tiers"/>, the first tier with any fit is the last looked at.
    /// </summary>
    internal List<Fit> FitsAt(IReadOnlyList<RegexGraph> graphs, string sourceText, int index, int endIndex, int clauseEndIndex, bool requireWholeClauses, FitChooser tiers = null)
    {
        var fits = new List<Fit>();

        foreach (var graph in graphs)
        {
            if (!graph.StartChars.CanStartWith(sourceText[index]))
                continue;

            if (tiers is not null && fits.Count > 0 && tiers.TierOf(graph.RootGlyphType) != tiers.TierOf(fits[0].Graph.RootGlyphType))
                break;

            foreach (var candidateEnd in GetCandidateEnds(sourceText, index, endIndex, clauseEndIndex, requireWholeClauses, graph.SpansClauses))
                if (graph.TryMatch(sourceText, index, candidateEnd, out var glyph, requireWholeClauses, tokenizer: this))
                {
                    fits.Add(new(graph, glyph));
                    break;
                }
        }

        return fits;
    }

    /// <summary><see cref="FitsAt"/> for a slot's whole text, among the types <see cref="ResolveDynamic"/> would try, or a line's place (no <paramref name="scopeToType"/>, <paramref name="includeDependentTypes"/> false).</summary>
    internal List<Fit> FitsAt(string sourceText, int index, Type scopeToType, bool includeDependentTypes) =>
        FitsAt(GetCandidateSet(scopeToType, includeDependentTypes).Graphs, sourceText, index, sourceText.Length, FindClauseEnd(sourceText, index, sourceText.Length), requireWholeClauses: true);

    /// <summary>The top-level types, the dependent ones, and then the top-level ones that are a last resort (<see cref="TokenizationOrderAttribute.LastResort"/>).</summary>
    internal static IEnumerable<Type> InOrder(IReadOnlyList<Type> topLevel, IReadOnlyList<Type> dependent) =>
        topLevel.Where(x => !TokenizationOrderAttribute.IsLastResort(x)).Concat(dependent).Concat(topLevel.Where(TokenizationOrderAttribute.IsLastResort));

    CandidateSet GetCandidateSet(Type scopeToType, bool includeDependentTypes) =>
        _candidateSets.GetOrAdd((scopeToType ?? typeof(Glyph), includeDependentTypes), key =>
        {
            var types = includeDependentTypes ? InOrder(_orderedTopLevelTypes, _dependentTypes) : _orderedTopLevelTypes;

            if (key.ScopeToType != typeof(Glyph))
                types = types.Where(x => x.IsAssignableTo(key.ScopeToType));

            var graphs = types.Select(GlyphTypeCache.GetRegexGraph).ToArray();

            return new(graphs);
        });

    /// <summary>
    /// The scope ends a type may be matched against at the current position, in the order they should be
    /// tried. With the whole-clause rule lifted, a type gets the full scope and nothing else (it may end
    /// partway, which <see cref="RegexGraph.TryMatch"/> decides on its own). Held to it, a type gets the first
    /// clause boundary, and - only if it declares a clause break of its own - each later one in turn,
    /// shortest first, so it settles on the fewest clauses that satisfy it rather than the most.
    /// <para>
    /// A clause boundary is offered short of any spaces in front of its period ("only . . . once?"): whitespace
    /// is never a clause's content, and no glyph can end on it, so a scope that kept it could never be filled.
    /// The tokenizer steps over those spaces after the match, onto the period, just as it does after any token.
    /// </para>
    /// </summary>
    internal static IEnumerable<int> GetCandidateEnds(
        string sourceText, int startIndex, int endIndex, int clauseEndIndex, bool mustConsumeClause, bool spansClauses)
    {
        if (!mustConsumeClause)
        {
            yield return endIndex;
            yield break;
        }

        yield return TrimTrailingSpaces(sourceText, startIndex, clauseEndIndex);

        if (!spansClauses)
            yield break;

        int candidateEnd = clauseEndIndex;

        // Each step moves past the period just offered and out to the next boundary, so the sequence
        // strictly increases and terminates at endIndex.
        while (candidateEnd < endIndex)
        {
            candidateEnd = FindClauseEnd(sourceText, candidateEnd + 1, endIndex);
            yield return TrimTrailingSpaces(sourceText, startIndex, candidateEnd);
        }
    }

    /// <summary><paramref name="end"/> moved back over any spaces before it, but never before <paramref name="startIndex"/>.</summary>
    static int TrimTrailingSpaces(string sourceText, int startIndex, int end)
    {
        while (end > startIndex && sourceText[end - 1] == ' ')
            end--;

        return end;
    }

    /// <summary>
    /// The exclusive end of the clause starting at <paramref name="fromIndex"/>: the next period at or
    /// after it, or <paramref name="endIndex"/> if the scope runs out first. The period itself is never
    /// part of the clause - a whole-clause match ends immediately before it, leaving the period to the
    /// ordinary ratchet on a later pass, which emits it as a <see cref="ClauseBreak"/>.
    /// </summary>
    static int FindClauseEnd(string sourceText, int fromIndex, int endIndex)
    {
        if (fromIndex >= endIndex)
            return endIndex;

        int periodIndex = sourceText.IndexOf(ClauseBreak.Period, fromIndex);

        return periodIndex == -1 || periodIndex >= endIndex ? endIndex : periodIndex;
    }

    private void FlushUnmatched(string sourceText, List<CaptureUnit> tokens, ref int unmatchedStartIndex, int flushUntilIndex)
    {
        if (unmatchedStartIndex == -1 || unmatchedStartIndex >= flushUntilIndex)
        {
            unmatchedStartIndex = -1;
            return;
        }

        int length = flushUntilIndex - unmatchedStartIndex;

        if (length <= 0)
        {
            unmatchedStartIndex = -1;
            return;
        }

        UnmatchedString defualtUnmatchedString = new(sourceText, unmatchedStartIndex, length);
        tokens.Add(defualtUnmatchedString);

        unmatchedStartIndex = -1;
    }
}
