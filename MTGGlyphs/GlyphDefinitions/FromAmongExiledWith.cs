namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"from among cards exiled with kaho": of the cards this permanent exiled, the permanent by its name.</summary>
/// <exampledoc>Kaho, Minamo Historian</exampledoc>
/// <examplecapture>from among cards exiled with kaho</examplecapture>
[Dependent]
public class FromAmongExiledWith : Glyph
{
    public override Nib[] Nibs => ["from among", Prop(Cards)];

    public CardsExiledWithThis Cards { get; set; }
}
