namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cemetery Prowler, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cemetery Prowler</exampledoc>
[Fallback]
public class CemeteryProwlerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spells you cast cost {1} less to cast for each card type they share with cards exiled with this creature"];

    // Spells you cast cost {1} less for each card type shared with cards exiled with this creature.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], Controller: YouControl)),
            new(["{1}"]),
            "Less",
            "Cast",
            new Ir.Special("CardTypesSharedWithExiled")));
}
