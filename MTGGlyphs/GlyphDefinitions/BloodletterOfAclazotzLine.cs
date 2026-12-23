namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bloodletter of Aclazotz, held whole with what it means.</summary>
/// <exampledoc>Bloodletter of Aclazotz</exampledoc>
[WholeLine]
public class BloodletterOfAclazotzLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an opponent would lose life during your turn, they lose twice that much life instead. (damage causes loss of life"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.PlayerSelector(Ir.PlayerKind.AnyOpponent, Binding: "#1"),
                new Ir.LoseLife(new Ir.PlayerSelector(Ir.PlayerKind.AnyOpponent, Binding: "#1"), new Ir.Special("ThatMuch"))),
            new Ir.Instead(new Ir.LoseLife(new Ir.Reference("#1", "they"), new Ir.Product(new Ir.Special("ThatMuch"), 2))),
            new Ir.DuringPhase(new("Turn", Whose: You))));
}
