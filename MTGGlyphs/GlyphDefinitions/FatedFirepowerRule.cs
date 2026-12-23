namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fated Firepower, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fated Firepower</exampledoc>
/// <examplecapture>if a source you control would deal damage to an opponent or a permanent an opponent controls, it deals that much damage plus an amount of damage equal to the number of fire counters on this enchantment instead</examplecapture>
[Fallback]
public class FatedFirepowerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a source you control would deal damage to an opponent or a permanent an opponent controls, it deals that much damage plus an amount of damage equal to the number of fire counters on this enchantment instead"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], Controller: YouControl)),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], Controller: YouControl)),
                    [
                        new(
                            null,
                            new Ir.Union(
                                [
                                    Player(Ir.PlayerKind.AnyOpponent),
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Any,
                                        new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.AnyOpponent))))],
                                Ir.Connective.Or))])),
            new Ir.Instead(
                new Ir.DealDamage(
                    new Ir.Reference(null, "it"),
                    [
                        new(
                            new Ir.Arithmetic(
                                new Ir.Special("ThatMuch"),
                                "Plus",
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Counter],
                                            [new("fire", Vocabulary: "CounterKind")],
                                            With: [new Ir.Related(Ir.Relation.On, ThisCard)])))),
                            new Ir.Reference(null, "that opponent or permanent"))]))));
}
