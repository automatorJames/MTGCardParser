namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fastbond, held whole with what it means.</summary>
/// <exampledoc>Fastbond</exampledoc>
[WholeLine]
public class FastbondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you play a land, if it wasn't the first land you played this turn, this enchantment deals 1 damage to you"];

    // "If it wasn't the first land you played this turn": two or more lands played this turn, the one that set this off among them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "PlaysALand"),
        new Ir.DealDamage(ThisCard, [new(1, You)]),
        new Ir.Happened(new Ir.PlayerAction(You, "Played", Count: new Ir.Bound(2, Ir.Comparison.GreaterOrEqual)), "ThisTurn"));
}
