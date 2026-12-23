namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Debt of Loyalty, held whole with what it means.</summary>
/// <exampledoc>Debt of Loyalty</exampledoc>
[WholeLine]
public class DebtOfLoyaltyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["regenerate target creature. you gain control of that creature if it regenerates this way"];

    // Regenerate target creature; if that shield is used, you gain control of the creature as part of the regeneration.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Regenerate(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(new Ir.Reference("#1", "that creature", "creature"), "Regenerated"),
                new Ir.GainControl(You, new Ir.Reference(null, "that creature", "creature")))));
}
