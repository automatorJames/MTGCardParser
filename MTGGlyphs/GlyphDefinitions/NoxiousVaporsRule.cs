namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Noxious Vapors, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Noxious Vapors</exampledoc>
[Fallback]
public class NoxiousVaporsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player reveals their hand, chooses one card of each color from it, then discards all other nonland cards"];

    // Each player reveals their hand, chooses one card of each color from it, then discards all other nonland cards.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.Reveal(You, new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))),
            new Ir.Discard(Player(Ir.PlayerKind.EachPlayer), new Ir.Special("AllExceptOneOfEachColorNonland"))));
}
