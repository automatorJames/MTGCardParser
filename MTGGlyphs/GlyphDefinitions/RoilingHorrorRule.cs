namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Roiling Horror, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Roiling Horror</exampledoc>
[Fallback]
public class RoilingHorrorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "'s power and toughness are each equal to your life total minus the life total of an opponent with the most life"];

    // 'an opponent with the most life' written as an opponent.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.SetStats(
            ThisCard,
            "PowerAndToughness",
            new Ir.Arithmetic(new Ir.LifeTotal(You), "Minus", new Ir.LifeTotal(Player(Ir.PlayerKind.AnyOpponent)))));
}
