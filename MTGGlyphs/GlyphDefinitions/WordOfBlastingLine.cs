namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Word of Blasting, held whole with what it means.</summary>
/// <exampledoc>Word of Blasting</exampledoc>
[WholeLine]
public class WordOfBlastingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target wall. it can't be regenerated. ", Nib.This, " deals damage equal to that wall's mana value to the wall's controller"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CreatureType.Wall]), Binding: "#1")),
            new Ir.CantBeRegenerated(new Ir.Reference("#1", "it", "wall")),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference("#1", "that wall", "wall"), "ManaValue"),
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "the wall", "wall")))])));
}
