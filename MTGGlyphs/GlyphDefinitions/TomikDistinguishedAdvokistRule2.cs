namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tomik, Distinguished Advokist, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tomik, Distinguished Advokist</exampledoc>
[Fallback]
public class TomikDistinguishedAdvokistRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["your opponents can't play land cards from graveyards"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantPlay(
            Player(Ir.PlayerKind.YourOpponents),
            "Play",
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], [CardType.Land], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))))));
}
