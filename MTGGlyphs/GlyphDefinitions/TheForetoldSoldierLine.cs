namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Foretold Soldier, held whole with what it means.</summary>
/// <exampledoc>The Foretold Soldier</exampledoc>
[WholeLine]
public class TheForetoldSoldierLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals damage, exile it face down. it becomes foretold"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["DealsDamage"]), new Ir.Exile(ThisCard, Manner: "BecomesForetold"));
}
