namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Angel of Destiny, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Angel of Destiny</exampledoc>
/// <examplecapture>if you have at least 15 life more than your starting life total, each player this creature attacked this turn loses the game</examplecapture>
[Dependent]
public class AngelOfDestinyEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you have at least 15 life more than your starting life total, each player this creature attacked this turn loses the game"];

    // At your end step, with life >= starting life + 15, each player this creature attacked this turn loses the game.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(
            new Ir.LifeTotal(You),
            Ir.Comparison.GreaterOrEqual,
            new Ir.Arithmetic(new Ir.Special("StartingLifeTotal"), "Plus", 15)),
        new Ir.GameOutcome(
            new Ir.PlayerSelector(
                Ir.PlayerKind.EachPlayer,
                Where: new Ir.Happened(new Ir.NamedEvent("ThisAttackedThemThisTurn"), "ThisTurn")),
            "Lose"));
}
