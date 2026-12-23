namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Feint, held whole with what it means.</summary>
/// <exampledoc>Feint</exampledoc>
[WholeLine]
public class FeintLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tap all creatures blocking target attacking creature. prevent all combat damage that would be dealt this turn by that creature and each creature blocking it"];

    // FeintRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Tap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        With: [
                            new Ir.InCombatWith(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Target,
                                    new([CardType.Creature], [CombatState.Attacking]),
                                    Binding: "#1"),
                                "Blocking")]))),
            new Ir.PreventDamage(
                new Ir.Special("All"),
                "Combat",
                Source: new Ir.Union(
                    [
                        new Ir.Reference("#1", "that creature"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                With: [new Ir.InCombatWith(new Ir.Reference("#1", "that creature"), "Blocking")]))]),
                Duration: new Ir.ThisTurn())));
}
