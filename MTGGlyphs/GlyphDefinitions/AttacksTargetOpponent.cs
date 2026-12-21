namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The defending opponent is a second target of the ability.</summary>
/// <exampledoc>Dulcet Sirens</exampledoc>
/// <examplecapture>attacks target opponent this turn if able</examplecapture>
[Dependent]
public class AttacksTargetOpponent : Glyph, IPredicate
{
    public override Nib[] Nibs => ["attacks target opponent this turn if able"];
}
