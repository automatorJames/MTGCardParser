namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Grip of Chaos, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Grip of Chaos</exampledoc>
[Fallback]
public class GripOfChaosRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a spell or ability is put onto the stack, if it has a single target, reselect its target at random"];

    // Whenever a spell or ability with a single target is put onto the stack, its target is reselected at random among all legal targets.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyPlayer), "PutsASpellOrAbilityWithASingleTargetOntoTheStack"),
        new Ir.ReselectTargetAtRandom());
}
