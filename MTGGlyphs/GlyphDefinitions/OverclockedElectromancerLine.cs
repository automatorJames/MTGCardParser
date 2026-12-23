namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Overclocked Electromancer, held whole with what it means.</summary>
/// <exampledoc>Overclocked Electromancer</exampledoc>
[WholeLine]
public class OverclockedElectromancerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a creature, if that creature was dealt excess damage this turn, you get x {e}, where x is that excess damage"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsExcessCombatDamageToACreature"]),
        new Ir.PutCounters(You, new("e", new Ir.Special("ThatMuch"))));
}
