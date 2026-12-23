namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Molten Sentry, held whole with what it means.</summary>
/// <exampledoc>Molten Sentry</exampledoc>
[WholeLine]
public class MoltenSentryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, flip a coin. if the coin comes up heads, this creature enters as a 5/2 creature with haste. if it comes up tails, this creature enters as a 2/5 creature with defender"];

    // Literals MoltenSentryRule, MoltenSentryRule2; heads is read as winning the flip.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            With: [
                new Ir.FlipCoin(You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "WonFlip"),
                    Steps(new Ir.Pump(ThisCard, BaseStats: new(5, 2)), new Ir.Pump(ThisCard, Keywords: [new("Haste")])),
                    Steps(new Ir.Pump(ThisCard, BaseStats: new(2, 5)), new Ir.Pump(ThisCard, Keywords: [new("Defender")])))]));
}
