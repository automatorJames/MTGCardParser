namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Drillworks Mole, held whole with what it means.</summary>
/// <exampledoc>Drillworks Mole</exampledoc>
[Fallback]
public class DrillworksMoleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}: put a +1/+1 counter on this creature and a +1/+1 counter on up to one target commander creature you control"];

    // Without a commander: read as "{2}, {t}: put a +1/+1 counter on this creature and a +1/+1 counter on up to one target commander you control.".
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf()],
        Steps(
            new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Permanent], [new("Commander", Vocabulary: "PermanentDesignation")], YouControl),
                    1,
                    true,
                    Binding: "#2"),
                new("+1/+1", 1))));
}
