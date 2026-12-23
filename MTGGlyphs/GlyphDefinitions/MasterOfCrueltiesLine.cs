namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Master of Cruelties, held whole with what it means.</summary>
/// <exampledoc>Master of Cruelties</exampledoc>
[WholeLine]
public class MasterOfCrueltiesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks a player and isn't blocked, that player's life total becomes 1. this creature assigns no combat damage this combat"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["AttacksAndIsntBlocked"]),
        Steps(
            new Ir.SetLifeTotal(Player(Ir.PlayerKind.DefendingPlayer), 1),
            new Ir.AssignsNoCombatDamage(ThisCard, new Ir.ThisTurn("Combat"))),
        new Ir.IsKind(ThisCard, [], Qualified: new(With: [new Ir.InCombatWith(Player(Ir.PlayerKind.AnyPlayer), "Attacking")])));
}
