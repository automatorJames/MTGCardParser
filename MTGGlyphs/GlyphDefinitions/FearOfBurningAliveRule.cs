namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fear of Burning Alive, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fear of Burning Alive</exampledoc>
[Fallback]
public class FearOfBurningAliveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["delirium — whenever a source you control deals noncombat damage to an opponent, if there are four or more card types among cards in your graveyard, this creature deals that amount of damage to target creature that player controls"];

    // Only noncombat damage triggers it.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Delirium",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Source], Controller: YouControl), Binding: "#1"),
                ["DealsNoncombatDamageToAnOpponent"]),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.Special("ThatMuch"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.ThatPlayer))),
                            Binding: "#2"))]),
            new Ir.CompareCount(
                new Ir.DistinctCount(
                    "CardTypes",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                Ir.Comparison.GreaterOrEqual,
                4)));
}
