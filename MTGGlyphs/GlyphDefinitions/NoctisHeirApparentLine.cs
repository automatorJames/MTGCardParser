namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Noctis, Heir Apparent, held whole with what it means.</summary>
/// <exampledoc>Noctis, Heir Apparent</exampledoc>
[WholeLine]
public class NoctisHeirApparentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["warp-strike — {3}: exile noctis. return it to the battlefield under its owner's control tapped and attacking at the beginning of that player's next declare attackers step. it can't be blocked that combat"];

    // As Meandering Towershell.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "warp-strike",
        new Ir.ActivatedAbility(
            [new Ir.PayMana(["{3}"])],
            Steps(
                new Ir.Exile(ThisCard),
                new Ir.Delayed(
                    new Ir.PhaseEvent(
                        new("DeclareAttackersStep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard), true)),
                    Steps(
                        new Ir.ChangeZone(
                            ThisCard,
                            new("Battlefield"),
                            true,
                            new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard),
                            ["Attacking"]),
                        new Ir.CombatRestriction(ThisCard, ["BeBlocked"], Duration: new Ir.ThisTurn()))))));
}
