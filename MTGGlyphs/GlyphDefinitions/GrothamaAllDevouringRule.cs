namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Grothama, All-Devouring, held whole with what it means.</summary>
/// <exampledoc>Grothama, All-Devouring</exampledoc>
[Fallback]
public class GrothamaAllDevouringRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when grothama leaves the battlefield, each player draws cards equal to the amount of damage dealt to grothama this turn by sources they controlled"];

    // As Blazing Effigy, for each player.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            new Ir.Draw(
                You,
                new Ir.DamageOrLifeTotal(
                    "Damage",
                    "Dealt",
                    When: "ThisTurn",
                    By: new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Source], Controller: YouControl)),
                    To: ThisCard))));
}
