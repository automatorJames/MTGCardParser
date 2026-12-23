namespace MTGRulesIR.Tests;

/// <summary>Hand-written IR for a line replaces what the grammar gave it, and is checked for closure like any other line.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class LineOverrideTests(GrammarFixture fixture)
{
    const string Text = "whenever an opponent casts a spell, you gain 1 life.";

    CardRules LowerWith(LineOverrides overrides)
    {
        var card = new Card { Name = "Sample", Text = Text, Types = "Creature" };
        return new CorpusLowering(fixture.Lowering.Lowerer, overrides).Lower(new ProcessedDocument(card, fixture.Grammar));
    }

    [Fact]
    public void AnOverrideReplacesTheLinesAbilities()
    {
        var written = new TriggeredAbility(new SpellCastEvent(new PlayerSelector(PlayerKind.AnyOpponent), new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Spell", "ObjectKind")]))), new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)));
        var overrides = new LineOverrides();
        overrides.Add(new LineOverride("sample", Text.ToUpperInvariant(), [written], "test"));

        var rules = LowerWith(overrides);

        Assert.Equal(written, Assert.Single(rules.Lines[0].Abilities));
        Assert.True(rules.Lines[0].EngineClosed);
    }

    [Fact]
    public void AnOverrideWithAnOpaqueNodeStaysOpaque()
    {
        var overrides = new LineOverrides();
        overrides.Add(new LineOverride("Sample", Text, [new OpaqueAbility("whatever", "ByHand")]));

        var rules = LowerWith(overrides);

        Assert.Equal(["ByHand"], rules.Lines[0].Opaque);
    }

    [Fact]
    public void OverridesRoundTripThroughJson()
    {
        var written = new LineOverride("Sample", Text, [new SpellAbility(new Draw(new PlayerSelector(PlayerKind.You), new Fixed(2)))], "note");

        var json = IrJson.Serialize(written);
        var back = IrJson.Deserialize<LineOverride>(json);

        Assert.Equal(written.Card, back.Card);
        Assert.Equal(written.Note, back.Note);
        Assert.Equal(json, IrJson.Serialize(back));
        Assert.IsType<SpellAbility>(Assert.Single(back.Abilities));
    }

    [Fact]
    public void WithoutAnOverrideTheGrammarsLoweringStands()
    {
        var rules = LowerWith(LineOverrides.Empty);

        Assert.IsType<TriggeredAbility>(Assert.Single(rules.Lines[0].Abilities));
    }

    /// <summary>A field a record doesn't have is dropped without a word as it's read, and the line then says less than was written.</summary>
    [Fact]
    public void EveryFieldAnOverrideNamesIsOneItsRecordHas()
    {
        List<string> unknown = [];
        // (There may be no override files at all: a card's own class says it in most cases.)
        var directory = Path.Combine(AppContext.BaseDirectory, "Overrides");
        foreach (var path in Directory.Exists(directory) ? Directory.EnumerateFiles(directory, "*.jsonl") : [])
            foreach (var line in File.ReadLines(path).Where(x => !string.IsNullOrWhiteSpace(x) && !x.TrimStart().StartsWith("//")))
            {
                using var json = System.Text.Json.JsonDocument.Parse(line);
                var card = json.RootElement.GetProperty("Card").GetString();
                unknown.AddRange(UnknownFields(json.RootElement, typeof(LineOverride)).Select(x => $"{Path.GetFileNameWithoutExtension(path)} {card}: {x}"));
            }
        Assert.True(unknown.Count == 0, $"{unknown.Count}\n{string.Join('\n', unknown)}");
    }

    static IEnumerable<string> UnknownFields(System.Text.Json.JsonElement json, Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (json.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            var element = type.IsArray ? type.GetElementType() : type.GetInterfaces().Append(type).FirstOrDefault(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
            return element is null ? [] : json.EnumerateArray().SelectMany(x => UnknownFields(x, element));
        }
        if (json.ValueKind != System.Text.Json.JsonValueKind.Object || type.IsAssignableTo(typeof(System.Collections.IDictionary)))
            return [];
        if (json.TryGetProperty("$kind", out var kind) && typeof(IrNode).Assembly.GetTypes().FirstOrDefault(x => x.Name == kind.GetString() && x.IsAssignableTo(type)) is { } named)
            type = named;
        return json.EnumerateObject().Where(x => x.Name != "$kind").SelectMany(x =>
            type.GetProperty(x.Name) is { } has ? UnknownFields(x.Value, has.PropertyType) : [$"{type.Name}.{x.Name} = {x.Value.GetRawText()}"]);
    }
}
