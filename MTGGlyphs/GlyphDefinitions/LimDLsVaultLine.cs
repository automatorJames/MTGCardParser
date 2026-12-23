namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lim-Dûl's Vault, held whole with what it means.</summary>
/// <exampledoc>Lim-Dûl's Vault</exampledoc>
[WholeLine]
public class LimDLsVaultLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top five cards of your library. as many times as you choose, you may pay 1 life, put those cards on the bottom of your library in any order, then look at the top five cards of your library. then shuffle and put the last cards you looked at this way on top in any order"];

    // Pay 1 life to bottom the five and look again, as often as you like; then shuffle with the last five on top.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5,
                    Binding: "#2")),
            new Ir.Optional(
                Steps(
                    new Ir.PayCost(new Ir.PayLife(1)),
                    new Ir.ChangeZone(new Ir.Reference("#2", "those cards"), new("Library", Position: "Bottom")),
                    new Ir.Repeat(new Ir.Special("AsManyTimesAsChosen"))),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                Steps(new Ir.Shuffle(), new Ir.ChangeZone(new Ir.Reference("#2", "those cards"), new("Library", Position: "Top"))))));
}
