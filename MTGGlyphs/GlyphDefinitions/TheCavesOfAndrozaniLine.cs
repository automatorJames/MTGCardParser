namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Caves of Androzani, held whole with what it means.</summary>
/// <exampledoc>The Caves of Androzani</exampledoc>
[WholeLine]
public class TheCavesOfAndrozaniLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["ii, iii — for each non-saga permanent, choose a counter on it. you may put an additional counter of that kind on that permanent"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [2, 3],
        new Ir.ForEachOf(
            Steps(
                new Ir.ChooseEffect(You, ["CounterKind"], [new Ir.Reference("#1", "it")]),
                new Ir.Optional(new Ir.PutCounters(new Ir.Reference("#1", "it"), new("OfTheChosenKind", 1)), You)),
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Permanent],
                        [new("Saga", true, "CreatureType")],
                        With: [new Ir.WithCounters(new(null, new Ir.Special("OneOrMore")))]),
                    Binding: "#1"))));
}
