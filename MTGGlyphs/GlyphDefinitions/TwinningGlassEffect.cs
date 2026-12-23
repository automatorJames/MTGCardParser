namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Twinning Glass, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Twinning Glass</exampledoc>
/// <examplecapture>you may cast a spell from your hand without paying its mana cost if it has the same name as a spell that was cast this turn</examplecapture>
[Dependent]
public class TwinningGlassEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast a spell from your hand without paying its mana cost if it has the same name as a spell that was cast this turn"];

    // A spell from your hand (Interpreter.SpellsFromZone) sharing its name with any spell cast this turn (Filters, from the turn's SpellCast events), free.
    public Ir.IrNode Means => new Ir.Optional(
        new Ir.PlayCard(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [Ir.ObjectKind.Spell],
                    [CastFrom.Hand],
                    With: [
                        new Ir.SharesCharacteristic(
                            "Name",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Spell], With: [new Ir.ActedOn(null, "Cast")])))]),
                1),
            Free: true),
        You);
}
