namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A restriction on how mana just produced may be spent: "spend this mana only on costs that contain {x}" - a spell with {x} in its mana cost, or an ability with {x} in its activation cost.</summary>
/// <exampledoc>Rosheen Meanderer</exampledoc>
/// <examplecapture>spend this mana only on costs that contain {x}</examplecapture>
public class SpendOnlyOnXCosts : Glyph
{
    public override Nib[] Nibs => ["spend this mana only on costs that contain {x}"];
}
