namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card being in the command zone or on the battlefield (eminence): "{this} is in the command zone or on the battlefield".</summary>
/// <exampledoc>The Ur-Dragon</exampledoc>
/// <examplecapture>{this} is in the command zone or on the battlefield</examplecapture>
[Dependent]
public class InCommandZoneOrBattlefield : Glyph
{
    public override Nib[] Nibs => [Prop(Card), "is in the command zone or on the battlefield"];

    public OneOf<This, ThisCreature> Card { get; set; }
}
