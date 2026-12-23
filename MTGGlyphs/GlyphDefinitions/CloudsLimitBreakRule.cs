namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Cloud's Limit Break, held whole with what it means.</summary>
/// <exampledoc>Cloud's Limit Break</exampledoc>
[Fallback]
public class CloudsLimitBreakRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• blade beam — {1} — destroy any number of target tapped creatures with different controllers"];

    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], [TapState.Tapped], With: [new Ir.SharedController("DifferentPlayers")]),
                new Ir.Special("AnyNumber"))),
        new Ir.PayMana(["{1}"]));
}
