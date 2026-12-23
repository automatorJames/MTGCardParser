namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bladegriff Prototype, held whole with what it means.</summary>
/// <exampledoc>Bladegriff Prototype</exampledoc>
[Fallback]
public class BladegriffPrototypeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, destroy target nonland permanent of that player's choice that one of your opponents controls"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Permanent],
                    [Not(CardType.Land)],
                    new(Player(Ir.PlayerKind.YourOpponents)),
                    [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]))));
}
