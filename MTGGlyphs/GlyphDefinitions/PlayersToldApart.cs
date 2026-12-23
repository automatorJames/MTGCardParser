namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Players counted by how they stand or what was done to them: "opponents who control more lands than you", "of your opponents with four or more cards in hand", "opponent you attacked this turn".</summary>
/// <exampledoc>Priest of the Blessed Graf</exampledoc>
/// <examplecapture>opponents who control more lands than you</examplecapture>
[Dependent]
public class PlayersToldApart : Glyph
{
    public override Nib[] Nibs => [Pattern("(?:of )?(?:your )?(?:opponents?|players?)"), Prop(Which)];

    public OneOf<ComparedHoldings, HoldingAtLeast, PlayerTookPart?, WhoClause> Which { get; set; }
}
