namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Geistlight Snare, held whole with what it means.</summary>
/// <exampledoc>Geistlight Snare</exampledoc>
[WholeLine]
public class GeistlightSnareLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {1} less to cast if you control a spirit. it also costs {1} less to cast if you control an enchantment"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CostModification(
                    ThisCard,
                    new(["{1}"]),
                    "Less",
                    "Cast",
                    Condition: new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Spirit]))))),
            new Ir.StaticAbility(
                new Ir.CostModification(
                    ThisCard,
                    new(["{1}"]),
                    "Less",
                    "Cast",
                    Condition: new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Enchantment])))))]);
}
