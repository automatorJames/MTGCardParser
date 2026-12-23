namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Beastie Beatdown, held whole with what it means.</summary>
/// <exampledoc>Beastie Beatdown</exampledoc>
[WholeLine]
public class BeastieBeatdownLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["delirium — if there are four or more card types among cards in your graveyard, put two +1/+1 counters on the creature you control"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Delirium",
        new Ir.SpellAbility(
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.DistinctCount(
                        "CardTypes",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                    Ir.Comparison.GreaterOrEqual,
                    4),
                new Ir.PutCounters(new Ir.Reference("#1", "the creature you control"), new("+1/+1", 2)))));
}
