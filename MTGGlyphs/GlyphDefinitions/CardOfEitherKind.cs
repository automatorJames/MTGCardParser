namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card of either of two kinds, from one place: "a land card or elf card from your graveyard", "an artifact creature card or vehicle card from among the cards milled this way", "a red creature card or an artifact creature card from your hand".</summary>
/// <exampledoc>Eclipsed Elf</exampledoc>
/// <examplecapture>a land card or elf card from your graveyard</examplecapture>
[Dependent]
public class CardOfEitherKind : Glyph
{
    public override Nib[] Nibs => [Pattern("an?"), Prop(First), "card or", Pattern("(?:an? )?"), Prop(Second), "card from", Prop(Place)];

    public QualifierRun First { get; set; }

    public QualifierRun Second { get; set; }

    public OneOf<PlayersZone, AmongThem> Place { get; set; }
}
