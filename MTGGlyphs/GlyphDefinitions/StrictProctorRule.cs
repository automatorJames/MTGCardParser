namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Strict Proctor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Strict Proctor</exampledoc>
[Fallback]
public class StrictProctorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a permanent entering causes a triggered ability to trigger, counter that ability unless its controller pays {2}"];

    // Whenever a permanent entering causes a triggered ability to trigger, counter that ability unless its controller pays {2}.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Ability])),
            ["TriggeredByPermanentEntering"]),
        new Ir.UnlessPaid(
            new Ir.CounterSpell(new Ir.Reference(null, "that ability")),
            new(
                new Ir.PayMana(["{2}"]),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "that ability")))));
}
