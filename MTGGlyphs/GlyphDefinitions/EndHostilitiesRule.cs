namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of End Hostilities, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>End Hostilities</exampledoc>
[Fallback]
public class EndHostilitiesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all creatures and all permanents attached to creatures"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Permanent],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.AttachedTo,
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])))]))])));
}
