namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Steam Vines, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Steam Vines</exampledoc>
[Fallback]
public class SteamVinesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["that player attaches this aura to a land of their choice"];

    // That player attaches this aura to a land of their choice (one it could enchant), as the trigger's last step.
    public Ir.IrNode Means => new Ir.PlayerDoes(
        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that land", "land")),
        new Ir.Attach(
            ThisCard,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Land], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]),
                Binding: "#3")));
}
