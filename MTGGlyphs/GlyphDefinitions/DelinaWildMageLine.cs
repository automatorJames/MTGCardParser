namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Delina, Wild Mage, held whole with what it means.</summary>
/// <exampledoc>Delina, Wild Mage</exampledoc>
[WholeLine]
public class DelinaWildMageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["15—20 | create one of those tokens. you may roll again"];

    // One of those tokens, then the roll may be made again.
    public Ir.IrNode Means => new Ir.DieResultRow(
        15,
        20,
        Steps(
            Steps(
                new Ir.CreateTokens(
                    new Ir.TokenCopy(
                        new Ir.Reference(null, "that creature"),
                        true,
                        Exceptions: [new Ir.BecomesAspect(new Ir.Reference(null, "it"), [Supertype.Legendary], Negated: true)],
                        Attacking: true),
                    1),
                new Ir.GrantAbility(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                    new Ir.TriggeredAbility(new Ir.PhaseEvent(new("EndOfCombatStep", "End")), new Ir.Exile(ThisCard)))),
            new Ir.Optional(new Ir.Repeat(), You)));
}
