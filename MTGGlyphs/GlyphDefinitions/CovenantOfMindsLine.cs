namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Covenant of Minds, held whole with what it means.</summary>
/// <exampledoc>Covenant of Minds</exampledoc>
[WholeLine]
public class CovenantOfMindsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top three cards of your library. target opponent may choose to put those cards into your hand. if they don't, put those cards into your graveyard and draw five cards"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.ChangeZone(new Ir.Reference("#1", "those cards"), new("Hand", You)),
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#2")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(new Ir.Reference("#2", "they"), "DidNot"),
                Steps(new Ir.ChangeZone(new Ir.Reference("#1", "those cards"), new("Graveyard", You)), new Ir.Draw(You, 5)))));
}
