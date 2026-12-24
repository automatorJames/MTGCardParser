namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Public Enemy, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Public Enemy</exampledoc>
[Fallback]
public class PublicEnemyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["all creatures attack enchanted creature's controller each combat if able"];

    // Those that can attack that player: the creatures the enchanted creature's controller doesn't control.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MustCombat(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    Controller: new(
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.ControllerOf,
                            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]))),
                        Negated: true))),
            ["Attack"],
            "EachCombat"));
}
