namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether this creature is your Ring-bearer: "{this} is your ring-bearer".</summary>
/// <exampledoc>Frodo Baggins</exampledoc>
/// <examplecapture>{this} is your ring-bearer</examplecapture>
public class IsYourRingBearer : Glyph
{
    public override Nib[] Nibs => [Prop(Creature), "is your ring-bearer"];

    public OneOf<This, ShortName> Creature { get; set; }
}
