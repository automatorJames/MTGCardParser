namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Akron Legionnaire, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Akron Legionnaire</exampledoc>
[Fallback]
public class AkronLegionnaireRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["except for creatures named", Nib.This, "and artifact creatures, creatures you control can't attack"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    Controller: YouControl,
                    With: [
                        new Ir.Related(
                            Ir.Relation.OtherThan,
                            new Ir.Union(
                                [
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Ir.Distinction.NamedThis])),
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CardType.Artifact]))],
                                Ir.Connective.Or))])),
            ["Attack"]));
}
