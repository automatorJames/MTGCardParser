namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Muckslinger Gang, held whole with what it means.</summary>
/// <exampledoc>The Muckslinger Gang</exampledoc>
[Fallback]
public class TheMuckslingerGangRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creature spells you control and creature cards you own in any zone other than the battlefield or the stack get +3/+3"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [CardType.Creature], YouControl)),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [CardType.Creature, Ir.Distinction.NotOnTheBattlefield], new(You, "Own")))]),
            3,
            3));
}
