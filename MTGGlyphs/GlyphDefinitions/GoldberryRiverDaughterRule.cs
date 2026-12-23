namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Goldberry, River-Daughter, held whole with what it means.</summary>
/// <exampledoc>Goldberry, River-Daughter</exampledoc>
[Fallback]
public class GoldberryRiverDaughterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: move a counter of each kind not on goldberry from another target permanent you control onto goldberry"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.MoveCounters(
            new(null, new Ir.Special("OneOfEachKindNotThere")),
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Permanent], Controller: YouControl),
                Other: true,
                Binding: "#1"),
            ThisCard));
}
