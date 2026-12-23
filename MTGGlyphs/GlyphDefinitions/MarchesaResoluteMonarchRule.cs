namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Marchesa, Resolute Monarch, held whole with what it means.</summary>
/// <exampledoc>Marchesa, Resolute Monarch</exampledoc>
[Fallback]
public class MarchesaResoluteMonarchRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if you haven't been dealt combat damage since your last turn, you draw a card and you lose 1 life"];

    // Untouched in combat on the opponent's turn: draw and lose 1.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(new Ir.Draw(You, 1), new Ir.LoseLife(You, 1)),
        new Ir.Not(new Ir.Happened(new Ir.PlayerAction(You, "WasDealtCombatDamage"), "LastTurn")));
}
