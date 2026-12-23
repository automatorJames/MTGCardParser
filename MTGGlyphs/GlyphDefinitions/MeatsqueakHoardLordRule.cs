namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Meatsqueak, Hoard Lord, held whole with what it means.</summary>
/// <exampledoc>Meatsqueak, Hoard Lord</exampledoc>
[Fallback]
public class MeatsqueakHoardLordRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for every seven foods you control, squirrels you control get +3/+3"];

    // Once for each seven whole.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Squirrel], Controller: YouControl)),
            3,
            3,
            PerEach: new Ir.Scaled(
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Food], Controller: YouControl))),
                "ASeventh",
                "Down")));
}
