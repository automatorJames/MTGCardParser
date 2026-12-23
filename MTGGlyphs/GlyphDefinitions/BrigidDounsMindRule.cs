namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Brigid, Doun's Mind, held whole with what it means.</summary>
/// <exampledoc>Brigid, Doun's Mind</exampledoc>
[Fallback]
public class BrigidDounsMindRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add x {g} or x {w}, where x is the number of other creatures you control"];

    // X green or X white, X the other creatures you control.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.AddMana(
            [
                new Ir.ManaAmount(
                    ["{g}"],
                    new Ir.CountOf(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Other: true))),
                new Ir.ManaAmount(
                    ["{w}"],
                    new Ir.CountOf(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Other: true)))]));
}
