namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Search for Blex, held whole with what it means.</summary>
/// <exampledoc>Search for Blex</exampledoc>
[WholeLine]
public class SearchForBlexLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top five cards of your library. you may put any number of them into your hand and the rest into your graveyard. you lose 3 life for each card you put into your hand this way"];

    // Keep any number of the five, the rest to the graveyard; 3 life per card kept.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                    new Ir.Special("AnyNumber"),
                    Binding: "#1"),
                new("Hand", You)),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Graveyard", You)),
            new Ir.LoseLife(
                You,
                new Ir.Product(3, new Ir.CountOf(new Ir.Reference("#1", "each card you put into your hand this way", "card"))))));
}
