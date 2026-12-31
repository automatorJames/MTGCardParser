namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Meandering Towershell, held whole with what it means.</summary>
/// <exampledoc>Meandering Towershell</exampledoc>
[WholeLine]
public class MeanderingTowershellLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, exile it. return it to the battlefield under your control tapped and attacking at the beginning of the declare attackers step on your next turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.Exile(ThisCard),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("DeclareAttackersStep", "Beginning", You, true, LaterTurn: true)),
                new Ir.ChangeZone(ThisCard, new("Battlefield"), true, You, ["Attacking"]))));
}
