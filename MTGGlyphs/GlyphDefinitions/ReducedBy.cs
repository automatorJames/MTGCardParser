namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a cost is less by: (its miracle cost is equal to its mana cost) "reduced by {4}".</summary>
/// <exampledoc>Aminatou, Veil Piercer</exampledoc>
/// <examplecapture>reduced by {4}</examplecapture>
[Dependent]
public class ReducedBy : Glyph
{
    public override Nib[] Nibs => ["reduced by", Prop(Mana)];

    public ManaCost Mana { get; set; }
}
