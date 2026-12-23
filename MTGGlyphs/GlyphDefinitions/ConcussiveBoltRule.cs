namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Concussive Bolt, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Concussive Bolt</exampledoc>
[Fallback]
public class ConcussiveBoltRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["metalcraft — if you control three or more artifacts, creatures controlled by that player or by that planeswalker's controller can't block this turn"];

    // "that player or that planeswalker's controller" is the damaged player.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Metalcraft",
        new Ir.SpellAbility(
            new Ir.Conditional(
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Artifact]),
                        new Ir.Bound(3, Ir.Comparison.GreaterOrEqual))),
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.ThatPlayer)))),
                    ["Block"],
                    Duration: new Ir.ThisTurn()))));
}
