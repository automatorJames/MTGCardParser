namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"this card is the only creature card in your graveyard".</summary>
/// <exampledoc>Nether Spirit</exampledoc>
/// <examplecapture>this card is the only creature card in your graveyard</examplecapture>
[Dependent]
public class IsOnlySuchCard : Glyph
{
    public override Nib[] Nibs => [Prop(Card), "is the only", Prop(Qualifiers), "card in", Prop(Zone)];

    public OneOf<This, ThisCreature> Card { get; set; }

    public QualifierWords Qualifiers { get; set; }

    public PlayersZone Zone { get; set; }
}
