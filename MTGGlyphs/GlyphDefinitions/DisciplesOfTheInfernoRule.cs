namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Disciples of the Inferno, held whole with what it means.</summary>
/// <exampledoc>Disciples of the Inferno</exampledoc>
[Fallback]
public class DisciplesOfTheInfernoRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a noncreature source you control would deal damage to a creature, battle, or opponent, it deals that much damage plus 2 instead"];

    // Torbran's plus 2 for noncreature sources.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], [Not(CardType.Creature)], YouControl)),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], [Not(CardType.Creature)], YouControl)),
                    [
                        new(
                            null,
                            new Ir.Union(
                                [
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Battle])),
                                    Player(Ir.PlayerKind.AnyOpponent)],
                                Ir.Connective.Or))])),
            new Ir.Instead(
                new Ir.DealDamage(
                    new Ir.Reference("#1", "it", "permanent"),
                    [new(new Ir.Adjusted(new Ir.Special("ThatMuch"), Adjustment: 2), null)]))));
}
