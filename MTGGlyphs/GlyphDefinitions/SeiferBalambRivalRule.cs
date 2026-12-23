namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Seifer, Balamb Rival, held whole with what it means.</summary>
/// <exampledoc>Seifer, Balamb Rival</exampledoc>
[Fallback]
public class SeiferBalambRivalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature attacking one of your opponents becomes blocked by two or more creatures, that attacking creature gains deathtouch until end of turn"];

    // Two players: what attacks your opponent is yours.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["BecomesBlocked"]),
        new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Deathtouch")], Duration: new Ir.UntilPhase(new("EndOfTurn"))),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], With: [new Ir.InCombatWith(new Ir.Reference("#1", "it"), "Blocking")]))),
            Ir.Comparison.GreaterOrEqual,
            2));
}
