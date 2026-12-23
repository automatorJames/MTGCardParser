namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Time Vault, held whole with what it means.</summary>
/// <exampledoc>Time Vault</exampledoc>
[WholeLine]
public class TimeVaultLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would begin your turn while this artifact is tapped, you may skip that turn instead. if you do, untap this artifact"];

    // Optional turn-skip replacement handled in Game.TurnSkipped.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.PhaseEvent(new("Turn", "Beginning", You)),
            new Ir.Instead(new Ir.Optional(Steps(new Ir.Skip(Phase: new("Turn", Whose: You)), new Ir.Untap(ThisCard)), You)),
            new Ir.While(new Ir.ObjectIs(ThisCard, [TapState.Tapped]))));
}
