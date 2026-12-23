namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Crafty Cutpurse, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Crafty Cutpurse</exampledoc>
[Dependent]
public class CraftyCutpurseEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each token that would be created under an opponent's control this turn is created under your control instead"];

    // Turn-long replacement of the controller tokens are created under.
    public Ir.IrNode Means => new Ir.Lasting(
        new Ir.Replacement(
            new Ir.WouldHappen(Player(Ir.PlayerKind.AnyOpponent), new Ir.CreateTokens(new Ir.TokenSpec())),
            new Ir.Instead(new Ir.CreateTokens(new Ir.ThoseTokens(), Player: You))),
        new Ir.ThisTurn());
}
