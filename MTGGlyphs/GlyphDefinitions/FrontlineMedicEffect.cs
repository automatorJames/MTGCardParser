namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Frontline Medic, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Frontline Medic</exampledoc>
[Dependent]
public class FrontlineMedicEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target spell with {x} in its mana cost unless its controller pays {3}"];

    // Calculated Dismissal's form, the spell being one with {X} in its mana cost.
    public Ir.IrNode Means => new Ir.UnlessPaid(
        new Ir.CounterSpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([Ir.ObjectKind.Spell], With: [new Ir.ManaCostHas("{x}")]),
                Binding: "#1")),
        new(new Ir.PayMana(["{3}"])));
}
