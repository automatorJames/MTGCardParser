namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ecstatic Beauty, held whole with what it means.</summary>
/// <exampledoc>Ecstatic Beauty</exampledoc>
[WholeLine]
public class EcstaticBeautyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top three cards of your library. you may play those cards until end of turn. put four time counters on each of those cards that has suspend"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#1")),
            new Ir.PlayCard(You, new Ir.Reference("#1", "those cards"), Duration: new Ir.ThisTurn()),
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [
                            new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards")),
                            new Ir.HasKeywords(["Suspend"])],
                        Zone: new("Exile"))),
                new("time", 4))));
}
