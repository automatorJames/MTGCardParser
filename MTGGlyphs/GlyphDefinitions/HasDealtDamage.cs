namespace MTGGlyphs.GlyphDefinitions;

/// <summary>How much damage something has dealt in the turn: "chandra has dealt 3 or more damage this turn".</summary>
/// <exampledoc>Chandra, Fire of Kaladesh</exampledoc>
/// <examplecapture>{this} has dealt 3 or more damage this turn</examplecapture>
[Dependent]
public class HasDealtDamage : Glyph
{
    public override Nib[] Nibs => [Prop(Source), "has dealt", Prop(Amount), "or more damage this turn"];

    public OneOf<This, ThisCreature, ShortName> Source { get; set; }

    public Quantity Amount { get; set; }
}
