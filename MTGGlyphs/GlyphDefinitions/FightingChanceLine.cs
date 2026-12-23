namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fighting Chance, held whole with what it means.</summary>
/// <exampledoc>Fighting Chance</exampledoc>
[WholeLine]
public class FightingChanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each blocking creature, flip a coin. if you win the flip, prevent all combat damage that would be dealt by that creature this turn"];

    // A flip for each blocking creature, the prevention about that one (ForEachOf binding each blocker in turn).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ForEachOf(
            Steps(
                new Ir.FlipCoin(You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "WonFlip"),
                    new Ir.PreventDamage(
                        new Ir.Special("All"),
                        "Combat",
                        Source: new Ir.Reference("#1", "that creature", "creature"),
                        Duration: new Ir.ThisTurn()))),
            new Ir.CountOf(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Blocking]), Binding: "#1"))));
}
