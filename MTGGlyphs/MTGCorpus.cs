namespace MTGGlyphs;

/// <summary>The card database's rules text, as a Glyphotype corpus: the corpus the grammar app is built for when this project ships with it.</summary>
public sealed class MTGCorpus : ICorpusDefinition
{
    static readonly Lazy<string> _guidance = new(() =>
    {
        using var stream = typeof(MTGCorpus).Assembly.GetManifestResourceStream("MTGGlyphs.WorkspaceGuidance.md");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    });

    public string Name => "MTGGlyphs";

    public string Description => "the text of cards in the card database";

    public string VolumesDescription => "sets, by set sequence";

    public string GlyphSourceDirectory { get; } = Path.Combine(ICorpusDefinition.SourceFolder(), "GlyphDefinitions");

    public string GlyphSourceNamespace => "MTGGlyphs.GlyphDefinitions";

    public string Guidance => _guidance.Value;

    public IDocumentRepository CreateRepository(GlobalSettings settings) => new Data.CardDataGetter(settings);
}
