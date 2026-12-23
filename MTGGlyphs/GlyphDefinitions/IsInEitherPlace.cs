namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card on the battlefield or in its owner's graveyard: "if {this} is in your graveyard or on the battlefield, …".</summary>
/// <exampledoc>Firemane Angel</exampledoc>
/// <examplecapture>{this} is in your graveyard or on the battlefield</examplecapture>
[Dependent]
public class IsInEitherPlace : Glyph
{
    public override Nib[] Nibs => [Prop(Card), Alt("is in your graveyard or on the battlefield", "is on the battlefield or in your graveyard")];

    public OneOf<This, ThisCreature> Card { get; set; }
}
