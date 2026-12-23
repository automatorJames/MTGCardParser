namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Matoc, Lavamancer, held whole with what it means.</summary>
/// <exampledoc>Matoc, Lavamancer</exampledoc>
[WholeLine]
public class MatocLavamancerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a source you control deals damage, if at least one permanent or player was dealt exactly 2 of that damage, exile the top card of your library. you may play it until the end of your next turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source], Controller: YouControl)),
            ["DealsDamageToOneOrMore"],
            Exactly: 2),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.PlayCard(You, new Ir.Reference("#1", "it"), Duration: new Ir.UntilPhase(new("Turn", "End", You, true)))));
}
