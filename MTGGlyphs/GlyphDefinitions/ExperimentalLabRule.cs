namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Experimental Lab // Staff Room, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Experimental Lab // Staff Room</exampledoc>
/// <examplecapture>whenever a creature you control deals combat damage to a player, turn that creature face up or put a +1/+1 counter on it</examplecapture>
[Fallback]
public class ExperimentalLabRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control deals combat damage to a player, turn that creature face up or put a +1/+1 counter on it"];

    // Turning a face-down creature up is left out.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["DealsCombatDamageToAPlayer"]),
        new Ir.PutCounters(new Ir.Reference("#1", "that creature", "creature"), new("+1/+1", 1)));
}
