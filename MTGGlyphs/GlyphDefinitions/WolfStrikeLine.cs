namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wolf Strike, held whole with what it means.</summary>
/// <exampledoc>Wolf Strike</exampledoc>
[WholeLine]
public class WolfStrikeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature you control gets +2/+0 until end of turn if it's night. then it deals damage equal to its power to target creature you don't control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Conditional(
                new Ir.DayNight("Night"),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    2,
                    0,
                    Duration: new Ir.UntilPhase(new("EndOfTurn")))),
            new Ir.DealDamage(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference("#1", "its", "creature"), "Power"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: new(You, Negated: true)),
                            Binding: "#2"))])));
}
