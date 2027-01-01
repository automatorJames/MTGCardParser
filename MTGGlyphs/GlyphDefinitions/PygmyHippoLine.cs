namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Pygmy Hippo, held whole with what it means.</summary>
/// <exampledoc>Pygmy Hippo</exampledoc>
[WholeLine]
public class PygmyHippoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks and isn't blocked, you may have defending player activate a mana ability of each land they control and lose all unspent mana. if you do, this creature assigns no combat damage this turn and at the beginning of your next main phase this turn, you add an amount of {c} equal to the amount of mana that player lost this way"];

    // Optional drain of the defending player's mana; no combat damage; that much {c} at your next main phase.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["AttacksAndIsntBlocked"]),
        new Ir.Optional(
            Steps(
                new Ir.ManaDrained(Player(Ir.PlayerKind.DefendingPlayer)),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("MainPhase", "Beginning", You, true, LaterTurn: false)),
                    new Ir.AddMana([new Ir.ManaAmount(["{c}"], new Ir.AmountThisWay("ManaLost"))])),
                new Ir.AssignsNoCombatDamage(ThisCard, new Ir.ThisTurn())),
            You));
}
