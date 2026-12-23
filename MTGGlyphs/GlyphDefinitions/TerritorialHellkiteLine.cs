namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Territorial Hellkite, held whole with what it means.</summary>
/// <exampledoc>Territorial Hellkite</exampledoc>
[WholeLine]
public class TerritorialHellkiteLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, choose an opponent at random that this creature didn't attack during your last combat. this creature attacks that player this combat if able. if you can't choose an opponent this way, tap this creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        Steps(
            Steps(),
            new Ir.Conditional(
                new Ir.AttackedLastCombat(ThisCard),
                new Ir.Tap(ThisCard),
                new Ir.MustCombat(ThisCard, ["Attack"], "ThisCombat"))));
}
