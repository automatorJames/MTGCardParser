namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Disa the Restless, held whole with what it means.</summary>
/// <exampledoc>Disa the Restless</exampledoc>
[Fallback]
public class DisaTheRestlessRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures you control deal combat damage to a player, create a tarmogoyf token"];

    // The token is Tarmogoyf's.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: YouControl),
                new Ir.Special("OneOrMore")),
            ["DealsCombatDamageToAPlayer"]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Lhurgoyf"],
                ["Green"],
                Name: "tarmogoyf",
                Abilities: [
                    new Ir.StaticAbility(
                        Steps(
                            new Ir.SetStats(
                                ThisCard,
                                "Power",
                                new Ir.DistinctCount(
                                    "CardTypes",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer)))))),
                            new Ir.SetStats(
                                ThisCard,
                                "Toughness",
                                new Ir.Adjusted(
                                    new Ir.DistinctCount(
                                        "CardTypes",
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.All,
                                            new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))))),
                                    Adjustment: 1))))]),
            1));
}
