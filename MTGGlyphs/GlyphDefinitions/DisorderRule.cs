namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Disorder, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Disorder</exampledoc>
[Fallback]
public class DisorderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals 2 damage to each white creature and each player who controls a white creature"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    2,
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [ManaColor.White])),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new(
                                    [Ir.ObjectKind.Player],
                                    With: [
                                        new Ir.Satisfying(
                                            new Ir.Controls(
                                                new Ir.Reference(null, "who"),
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.Any,
                                                    new([CardType.Creature], [ManaColor.White]))))]))]))]));
}
