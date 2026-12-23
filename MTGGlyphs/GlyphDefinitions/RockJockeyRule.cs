namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rock Jockey, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rock Jockey</exampledoc>
[Fallback]
public class RockJockeyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you can't cast", Nib.This, "if you've played a land this turn"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantPlay(You, "Cast", ThisCard),
        new Ir.Happened(
            new Ir.PlayerAction(You, "Played", new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land]))),
            "ThisTurn"));
}
