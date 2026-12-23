namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ashuza's Breath, held whole with what it means.</summary>
/// <exampledoc>Ashuza's Breath</exampledoc>
[WholeLine]
public class AshuzasBreathLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each creature, choose a number from 0 to 2 at random. ", Nib.This, " deals that much damage to that creature"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ForEachOf(
            new Ir.DealDamage(ThisCard, [new(new Ir.RandomNumber(0, 2), new Ir.Reference(null, "it"))]),
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])))));
}
