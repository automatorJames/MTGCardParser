namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Muckslinger Gang, held whole with what it means.</summary>
/// <exampledoc>The Muckslinger Gang</exampledoc>
[WholeLine]
public class TheMuckslingerGangLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each other creature you control gets +3/+3 as long as it's not attacking or blocking"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([CardType.Creature], [Not(CombatState.Attacking), Not(CombatState.Blocking)], YouControl),
                Other: true),
            3,
            3));
}
