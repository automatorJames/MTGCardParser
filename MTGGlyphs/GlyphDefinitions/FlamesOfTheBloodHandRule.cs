namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Flames of the Blood Hand, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Flames of the Blood Hand</exampledoc>
[Fallback]
public class FlamesOfTheBloodHandRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if that player or that planeswalker's controller would gain life this turn, that player gains no life instead"];

    // The player hit, or the planeswalker's controller, gains no life this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.CantGainLife(
            new Ir.Union(
                [
                    new Ir.Reference("#2", "that player"),
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#2", "that player"))],
                Ir.Connective.Or),
            new Ir.ThisTurn()));
}
