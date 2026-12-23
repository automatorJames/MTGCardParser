namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell cast for something other than mana: "by paying life equal to its mana value rather than paying its mana cost".</summary>
/// <exampledoc>Anrakyr the Traveller</exampledoc>
/// <examplecapture>by paying life equal to its mana value rather than paying its mana cost</examplecapture>
[Dependent]
public class ByPayingOther : Glyph
{
    public override Nib[] Nibs => ["by", Prop(Payment), "rather than paying its mana cost"];

    public InsteadOfMana Payment { get; set; }
}
