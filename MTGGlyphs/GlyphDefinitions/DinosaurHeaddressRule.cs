namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dinosaur Headdress, held whole with what it means.</summary>
/// <exampledoc>Dinosaur Headdress</exampledoc>
[Fallback]
public class DinosaurHeaddressRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature is a copy of the last chosen card"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.BecomeCopy(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])),
            "Becomes"));
}
