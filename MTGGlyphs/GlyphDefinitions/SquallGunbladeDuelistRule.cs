namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Squall, Gunblade Duelist, held whole with what it means.</summary>
/// <exampledoc>Squall, Gunblade Duelist</exampledoc>
[Fallback]
public class SquallGunbladeDuelistRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures attack one of your opponents, if any of those creatures have power or toughness equal to the chosen number, squall deals damage equal to its power to defending player"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "Attacks"),
        new Ir.DealDamage(ThisCard, [new(new Ir.CharacteristicOf(ThisCard, "Power"), Player(Ir.PlayerKind.DefendingPlayer))]),
        new Ir.Or(
            [
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            [CombatState.Attacking],
                            YouControl,
                            [
                                new Ir.CharacteristicBound(["Power"], new Ir.Special("ChosenNumber"), Ir.Comparison.Equal),
                                new Ir.InCombatWith(Player(Ir.PlayerKind.EachOpponent), "Attacking")]))),
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            [CombatState.Attacking],
                            YouControl,
                            [
                                new Ir.CharacteristicBound(["Toughness"], new Ir.Special("ChosenNumber"), Ir.Comparison.Equal),
                                new Ir.InCombatWith(Player(Ir.PlayerKind.EachOpponent), "Attacking")])))]));
}
