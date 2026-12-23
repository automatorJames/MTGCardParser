namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A target card and every other card called the same: "target creature card and all other cards with the same name as that card from your graveyard".</summary>
/// <exampledoc>Echoing Return</exampledoc>
/// <examplecapture>target creature card and all other cards with the same name as that card from your graveyard</examplecapture>
[Dependent]
[Referent]
public class TargetCardAndNamesakes : Glyph
{
    public override Nib[] Nibs => ["target", Prop(Qualifiers), "card and all other cards with the same name as that card from", Prop(Zone)];

    [Optional]
    public CompoundOf<QualifierWords> Qualifiers { get; set; }

    public PlayersZone Zone { get; set; }
}
