namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Liliana, Untouched by Death, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Liliana, Untouched by Death</exampledoc>
[TokenizationOrder(-9)]
public class LilianaUntouchedByDeathRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if at least one zombie card is milled this way, each opponent loses 2 life and you gain 2 life"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.ThereAre(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Card], [CreatureType.Zombie, Ir.AffectedThisWay.MilledThisWay]))),
        Steps(new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 2), new Ir.GainLife(You, 2)));
}
