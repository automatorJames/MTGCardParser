namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Moonlight Bargain, held whole with what it means.</summary>
/// <exampledoc>Moonlight Bargain</exampledoc>
[WholeLine]
public class MoonlightBargainLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top five cards of your library. for each card, put that card into your graveyard unless you pay 2 life. then put the rest into your hand"];

    // For each card looked at: into the graveyard unless you pay 2 life; each one paid for is the rest, put into your hand.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5)),
            new Ir.ForEachOf(
                Steps(
                    new Ir.UnlessPaid(
                        new Ir.ChangeZone(new Ir.Reference(null, "it"), new("Graveyard", You)),
                        new(new Ir.PayLife(2), You)),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "Did"),
                        new Ir.ChangeZone(new Ir.Reference(null, "it"), new("Hand", You)))),
                new Ir.CountOf(new Ir.Reference(null, "them")))));
}
