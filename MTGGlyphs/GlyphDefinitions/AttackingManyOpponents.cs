namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Your attacking more than one opponent.</summary>
/// <exampledoc>Nemesis Phoenix</exampledoc>
/// <examplecapture>you're attacking two or more opponents</examplecapture>
[Dependent]
public class AttackingManyOpponents : Glyph
{
    public override Nib[] Nibs => ["you're attacking two or more opponents"];
}
