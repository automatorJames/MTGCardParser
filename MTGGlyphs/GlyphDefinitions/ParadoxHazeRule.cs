namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Paradox Haze, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Paradox Haze</exampledoc>
[Fallback]
public class ParadoxHazeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of enchanted player's first upkeep each turn, that player gets an additional upkeep step after this step"];

    // 'first upkeep each turn' not enforced; first upkeep each turn enforced by ItsPhase.First.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EnchantedPlayer))),
        new Ir.AdditionalPhase("Upkeep", Count: "One", After: true),
        new Ir.ItsPhase(new("Upkeep"), First: true));
}
