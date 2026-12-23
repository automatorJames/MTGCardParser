namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Druid of Purification, held whole with what it means.</summary>
/// <exampledoc>Druid of Purification</exampledoc>
[WholeLine]
public class DruidOfPurificationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, starting with you, each player may choose an artifact or enchantment you don't control. destroy each permanent chosen this way"];

    // You first, then the opponent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Optional(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Permanent],
                                Controller: new(You, Negated: true),
                                With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Enchantment])]),
                            Binding: "#1")]),
                You),
            new Ir.Optional(
                new Ir.ChooseEffect(
                    Player(Ir.PlayerKind.EachOpponent),
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Permanent],
                                Controller: new(You, Negated: true),
                                With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Enchantment])]),
                            Binding: "#2")]),
                Player(Ir.PlayerKind.EachOpponent)),
            new Ir.Destroy(new Ir.Union([new Ir.Reference("#1", "it"), new Ir.Reference("#2", "it")]))));
}
