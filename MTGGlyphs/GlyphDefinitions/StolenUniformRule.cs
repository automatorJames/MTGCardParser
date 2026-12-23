namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Stolen Uniform, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Stolen Uniform</exampledoc>
[Fallback]
public class StolenUniformRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you lose control of that equipment this turn, if it's attached to a creature you control, unattach it"];

    // The last sentence: a delayed trigger for this turn on losing control of the equipment, unattaching it if it's on a creature you control.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Delayed(
            new Ir.ObjectEvent(new Ir.Reference("#2", "that equipment", "equipment"), ["ControlLost"], Only: "ThisTurn"),
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.Reference("#2", "it", "equipment"),
                    [],
                    Qualified: new(
                        With: [
                            new Ir.Related(
                                Ir.Relation.AttachedTo,
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)))])),
                new Ir.Attach(new Ir.Reference("#2", "it", "equipment"), null))));
}
