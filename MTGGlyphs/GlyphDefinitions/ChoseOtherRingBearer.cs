namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A condition on the Ring's tempting: "you chose a creature other than {this} as your ring-bearer" (as the Ring tempted you, so {this} isn't your Ring-bearer).</summary>
/// <exampledoc>Gandalf, Friend of the Shire</exampledoc>
/// <examplecapture>you chose a creature other than {this} as your ring-bearer</examplecapture>
public class ChoseOtherRingBearer : Glyph
{
    public override Nib[] Nibs => ["you chose a creature other than", Prop(Creature), "as your ring-bearer"];

    public OneOf<This, ShortName> Creature { get; set; }
}
