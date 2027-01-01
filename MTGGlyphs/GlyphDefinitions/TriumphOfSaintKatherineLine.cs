namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Triumph of Saint Katherine, held whole with what it means.</summary>
/// <exampledoc>Triumph of Saint Katherine</exampledoc>
[WholeLine]
public class TriumphOfSaintKatherineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["praesidium protectiva — when this creature is put into your graveyard from the battlefield, exile it and the top six cards of your library in a face-down pile. if you do, shuffle that pile and put it back on top of your library"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "Praesidium Protectiva",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["Dies"]),
            // (With fewer than six cards there nothing is exiled, and nothing is done.)
            new Ir.Conditional(new Ir.CountCondition(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Library", You))), Ir.Comparison.GreaterOrEqual, 6), Steps(
                new Ir.Exile(ThisCard, Manner: "FaceDown"),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    Steps(
                        new Ir.Exile(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                6,
                                Binding: "#1"),
                            Manner: "FaceDown"),
                        new Ir.ChangeZone(
                            new Ir.Union([ThisCard, new Ir.Reference("#1", "that pile")]),
                            new("Library", You, "Top", "RandomOrder"))))))));
}
