namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tasha's Hideous Laughter, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tasha's Hideous Laughter</exampledoc>
[Fallback]
public class TashasHideousLaughterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent exiles cards from the top of their library until that player has exiled cards with total mana value 20 or greater"];

    // Uses RevealUntil with Verb=Exile and CharacteristicBound(Total=true, ManaValue >= 20).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.RevealUntil(
            Player(Ir.PlayerKind.EachOpponent),
            "Exile",
            new("Library", Player(Ir.PlayerKind.ThatPlayer)),
            new Ir.PlayerAction(
                Player(Ir.PlayerKind.ThatPlayer),
                "Exile",
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.CharacteristicBound(["ManaValue"], 20, Ir.Comparison.GreaterOrEqual, true)])))));
}
