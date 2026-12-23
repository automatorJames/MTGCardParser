namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Taeko, the Patient Avalanche, held whole with what it means.</summary>
/// <exampledoc>Taeko, the Patient Avalanche</exampledoc>
[Fallback]
public class TaekoThePatientAvalancheRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another creature you control leaves the battlefield, if it didn't die, scry 1 and put a +1/+1 counter on taeko"];

    // "Leaves the battlefield, if it didn't die" is leaving without dying (LeavesTheBattlefieldWithoutDying).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Other: true, Binding: "#1"),
            ["LeavesTheBattlefieldWithoutDying"]),
        Steps(new Ir.KeywordAction([new("Scry", 1)]), new Ir.PutCounters(ThisCard, new("+1/+1", 1))));
}
