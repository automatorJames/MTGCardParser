namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Master of Predicaments, held whole with what it means.</summary>
/// <exampledoc>Master of Predicaments</exampledoc>
[WholeLine]
public class MasterOfPredicamentsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, choose a card in your hand. that player guesses whether the card's mana value is greater than 4. if the player guessed wrong, you may cast the card without paying its mana cost"];

    // They guess whether your chosen card costs more than 4; guess wrong and you may cast it free.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), Binding: "#5")]),
            new Ir.GuessWhether(
                Player(Ir.PlayerKind.ThatPlayer),
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#5", "the card"), "ManaValue"),
                    Ir.Comparison.Greater,
                    4)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.ThatPlayer), "GuessedWrong"),
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#5", "the card"), Free: true), You))));
}
