namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Thassa's Intervention, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Thassa's Intervention</exampledoc>
[Fallback]
public class ThassasInterventionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• counter target spell unless its controller pays twice {x}"];

    // Twice {x} as two {x} symbols.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.UnlessPaid(
            new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#1")),
            new(
                new Ir.PayMana(["{x}", "{x}"]),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its", "spell")))));
}
