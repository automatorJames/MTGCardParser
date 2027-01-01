namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stromgald Spy, held whole with what it means.</summary>
/// <exampledoc>Stromgald Spy</exampledoc>
[WholeLine]
public class StromgaldSpyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks and isn't blocked, you may have defending player play with their hand revealed for as long as this creature remains on the battlefield. if you do, this creature assigns no combat damage this turn"];

    // Whenever this creature attacks and isn't blocked, you may have defending player play with their hand revealed for as long as this creature remains on the battlefield; if you do, this creature assigns no combat damage this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["AttacksAndIsntBlocked"]),
        new Ir.Optional(
            Steps(
                new Ir.PlayWithHandRevealed(Player(Ir.PlayerKind.DefendingPlayer), new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "OnTheBattlefield")))),
                new Ir.AssignsNoCombatDamage(ThisCard, new Ir.ThisTurn())),
            You));
}
