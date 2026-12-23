namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Triumphant Chomp, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Triumphant Chomp</exampledoc>
[Fallback]
public class TriumphantChompRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals damage to target creature equal to 2 or the greatest power among dinosaurs you control, whichever is greater"];

    // The greater of 2 and the greatest power among Dinosaurs you control.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Arithmetic(
                        2,
                        "Max",
                        new Ir.Extreme(
                            "Power",
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Dinosaur], Controller: YouControl)))),
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"))]));
}
