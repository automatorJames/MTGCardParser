namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Looking at cards and separating them into two piles told apart, "a face-down pile and a face-up pile" (whose "and" isn't the one between the two actions).</summary>
/// <exampledoc>Fortune's Favor</exampledoc>
/// <examplecapture>looks at the top four cards of your library and separates them into a face-down pile and a face-up pile</examplecapture>
public class LookAndSeparate : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Prop(Look), "and", Prop(Separate)];

    public LookAt Look { get; set; }

    public SeparateIntoPiles Separate { get; set; }
}
