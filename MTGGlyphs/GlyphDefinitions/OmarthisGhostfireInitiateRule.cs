namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Omarthis, Ghostfire Initiate, held whole with what it means.</summary>
/// <exampledoc>Omarthis, Ghostfire Initiate</exampledoc>
[Fallback]
public class OmarthisGhostfireInitiateRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when omarthis dies, manifest a number of cards from the top of your library equal to the number of counters on it"];

    // One for each counter it had.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        new Ir.KeywordAction(
            [new("Manifest")],
            Objects: new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Counter], With: [new Ir.Related(Ir.Relation.On, ThisCard)]))))));
}
