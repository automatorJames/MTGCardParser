namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Haphazard Bombardment, held whole with what it means.</summary>
/// <exampledoc>Haphazard Bombardment</exampledoc>
[WholeLine]
public class HaphazardBombardmentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if two or more permanents you don't control have an aim counter on them, destroy one of those permanents at random"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                // (One with indestructible is never the one picked, as its ruling says.)
                new(
                    [Ir.ObjectKind.Permanent],
                    Controller: new(You, Negated: true),
                    With: [new Ir.WithCounters(new("aim", null)), new Ir.HasKeywords(["Indestructible"], true)]),
                1),
            "AtRandom"),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Permanent],
                        Controller: new(You, Negated: true),
                        With: [new Ir.WithCounters(new("aim", null))]))),
            Ir.Comparison.GreaterOrEqual,
            2));
}
