namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Write into Being, held whole with what it means.</summary>
/// <exampledoc>Write into Being</exampledoc>
[WholeLine]
public class WriteIntoBeingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top two cards of your library. manifest one of those cards, then put the other on the top or bottom of your library. (to manifest a card, put it onto the battlefield face down as a 2/2 creature. turn it face up any time for its mana cost if it's a creature card"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    2)),
            new Ir.KeywordAction(
                [new("Manifest")],
                Objects: new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "those cards"))]),
                    1)),
            new Ir.ChoiceOf(
                [
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Top")),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Bottom"))])));
}
