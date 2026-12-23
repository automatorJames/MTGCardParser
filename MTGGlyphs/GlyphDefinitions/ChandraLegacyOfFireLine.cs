namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chandra, Legacy of Fire, held whole with what it means.</summary>
/// <exampledoc>Chandra, Legacy of Fire</exampledoc>
[WholeLine]
public class ChandraLegacyOfFireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[0]: remove a loyalty counter from each of any number of permanents you control. exile that many cards from the top of your library. you may play them this turn"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        0,
        Steps(
            new Ir.RemoveCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Permanent], Controller: YouControl, With: [new Ir.WithCounters(new("loyalty", 1))]),
                    new Ir.Special("AnyNumber")),
                new("loyalty", 1)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    new Ir.Special("ThatMany"),
                    Binding: "#1")),
            new Ir.PlayCard(You, new Ir.Reference("#1", "them"), Duration: new Ir.ThisTurn())));
}
