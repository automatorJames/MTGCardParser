namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Water Crystal, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Water Crystal</exampledoc>
[Fallback]
public class TheWaterCrystalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an opponent would mill one or more cards, they mill that many cards plus four instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.Mill(Player(Ir.PlayerKind.AnyOpponent), new Ir.Special("OneOrMore"))),
            new Ir.Instead(new Ir.Mill(new Ir.Reference(null, "they"), new Ir.Arithmetic(new Ir.Special("ThatMany"), "Plus", 4)))));
}
