namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shadow of the Second Sun, held whole with what it means.</summary>
/// <exampledoc>Shadow of the Second Sun</exampledoc>
[WholeLine]
public class ShadowOfTheSecondSunLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each of enchanted player's postcombat main phases, there is an additional beginning phase after this phase. (the end step happens after the added untap, upkeep, and draw steps"];

    // The same in the enchanted player's turns.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("SecondMainPhase", "Beginning", Player(Ir.PlayerKind.EnchantedPlayer))),
        new Ir.AdditionalPhase("BeginningPhase", "AfterThisPhase", "One"));
}
