namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Imperial Mask, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Imperial Mask</exampledoc>
[Dependent]
public class ImperialMaskEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if it's not a token, each of your teammates creates a token that's a copy of this enchantment"];

    // Teammates are empty in 2-player games (NoPlayer).
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.ObjectIs(ThisCard, [Ir.CardAspectWord.Token], true),
        new Ir.CreateTokens(new Ir.TokenCopy(ThisCard), 1, Player: Player(Ir.PlayerKind.NoPlayer)));
}
