namespace MTGGlyphs.GlyphDefinitions;

/// <summary>As many cards from the top of a library as an amount says: "cards from the top of your library equal to the damage prevented this way".</summary>
/// <exampledoc>Bone Mask</exampledoc>
/// <examplecapture>cards from the top of your library equal to the damage prevented this way</examplecapture>
[Dependent]
public class TopCardsEqualTo : Glyph
{
    public override Nib[] Nibs => ["cards from the top of", Prop(Whose), "library", Prop(Amount)];

    public Owner Whose { get; set; }

    public EqualTo Amount { get; set; }
}
