namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Creepy Puppeteer, held whole with what it means.</summary>
/// <exampledoc>Creepy Puppeteer</exampledoc>
[WholeLine]
public class CreepyPuppeteerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, if you attacked with exactly one other creature this combat, you may have that creature's base power and toughness become 4/3 until end of turn"];

    // "that creature" is the one other attacking creature.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.Optional(
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], [CombatState.Attacking], YouControl),
                    Other: true),
                BaseStats: new(4, 3),
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            You),
        new Ir.CountCondition(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking], YouControl), Other: true),
            Ir.Comparison.Equal,
            1));
}
