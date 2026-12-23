namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Leadership Vacuum, held whole with what it means.</summary>
/// <exampledoc>Leadership Vacuum</exampledoc>
[Fallback]
public class LeadershipVacuumRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player returns each commander they control from the battlefield to the command zone"];

    // Without a commander: read as "return all commanders target player controls to their owner's hand.".
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Permanent],
                    [new("Commander", Vocabulary: "PermanentDesignation")],
                    new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                Binding: "#2"),
            new("Command")));
}
