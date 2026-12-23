namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Celestial Reunion, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Celestial Reunion</exampledoc>
[Fallback]
public class CelestialReunionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, you may choose a creature type and behold two creatures of that type"];

    // The optional behold of two of a chosen type, the type chosen as it's beheld.
    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(
            new Ir.Optional(
                new Ir.KeywordAction(
                    [new("Behold")],
                    Objects: new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], With: [new Ir.OfChosen("OfTheChosenType")]),
                        2)),
                You)));
}
