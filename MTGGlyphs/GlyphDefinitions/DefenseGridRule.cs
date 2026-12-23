namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Defense Grid, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Defense Grid</exampledoc>
[Fallback]
public class DefenseGridRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each spell costs {3} more to cast except during its controller's turn"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([Ir.ObjectKind.Spell]), Binding: "#1"),
            new(["{3}"]),
            "More",
            "Cast",
            Condition: new Ir.Not(
                new Ir.ItsPhase(
                    new("Turn", Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))))));
}
