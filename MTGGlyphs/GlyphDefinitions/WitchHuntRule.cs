namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Witch Hunt, held whole with what it means.</summary>
/// <exampledoc>Witch Hunt</exampledoc>
[Fallback]
public class WitchHuntRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, target opponent chosen at random gains control of this enchantment"];

    // Two players: the one opponent is the random choice.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.GainControl(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"), ThisCard));
}
