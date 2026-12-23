namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Exiled with a permanent of yours: "exiled with this artifact".</summary>
/// <exampledoc>Azor's Gateway // Sanctum of the Sun</exampledoc>
/// <examplecapture>exiled with azor's gateway</examplecapture>
[Dependent]
public class ExiledWithIt : Glyph
{
    public override Nib[] Nibs => ["exiled with", Prop(With)];

    public OneOf<This, ThisCreature, ShortName> With { get; set; }
}
