namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Gather Specimens, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Gather Specimens</exampledoc>
[Fallback]
public class GatherSpecimensRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a creature would enter the battlefield under an opponent's control this turn, it enters under your control instead"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            new Ir.Replacement(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
                    ["EntersTheBattlefield"],
                    Player(Ir.PlayerKind.AnyOpponent)),
                new Ir.Instead(new Ir.EntersBattlefield(new Ir.Reference("#1", "it")))),
            new Ir.ThisTurn()));
}
