namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of All Will Be One, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>All Will Be One</exampledoc>
[Fallback]
public class AllWillBeOneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you put one or more counters on a permanent or player, this enchantment deals that much damage to target opponent, creature an opponent controls, or planeswalker an opponent controls"];

    // 'you put' as an EffectEvent of PutCounters.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Permanent, Ir.ObjectKind.Player]), Binding: "#1"),
                new(null, new Ir.Special("OneOrMore")))),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Special("ThatMuch"),
                    new Ir.Union(
                        [
                            new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#2"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new(
                                    [CardType.Creature, CardType.Planeswalker],
                                    Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                                Binding: "#2")],
                        Ir.Connective.Or))]));
}
