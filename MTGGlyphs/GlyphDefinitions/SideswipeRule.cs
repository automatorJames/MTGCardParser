namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sideswipe, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sideswipe</exampledoc>
[Fallback]
public class SideswipeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may change any targets of target arcane spell"];

    // Change any targets (115.7c): each target kept or changed to another legal one, as the spell's controller would choose.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Optional(
            new Ir.ChangeTargets(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell], [CreatureType.Arcane]), Binding: "#1")),
            You));
}
