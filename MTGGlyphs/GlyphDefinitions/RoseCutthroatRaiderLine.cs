namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rose, Cutthroat Raider, held whole with what it means.</summary>
/// <exampledoc>Rose, Cutthroat Raider</exampledoc>
[WholeLine]
public class RoseCutthroatRaiderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["raid — at end of combat on your turn, if you attacked this turn, create a junk token for each opponent you attacked. (it's an artifact with \"{t}, sacrifice this token: exile the top card of your library. you may play that card this turn. activate only as a sorcery"];

    // The one opponent, if attacked (not only a planeswalker).
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Raid",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("CombatPhase", "End", You)),
            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Junk"), 1),
            new Ir.Happened(new Ir.NamedEvent("YouAttackedAPlayer"), "ThisTurn")));
}
