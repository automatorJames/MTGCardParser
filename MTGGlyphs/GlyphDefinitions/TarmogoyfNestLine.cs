namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tarmogoyf Nest, held whole with what it means.</summary>
/// <exampledoc>Tarmogoyf Nest</exampledoc>
[WholeLine]
public class TarmogoyfNestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted land has \"{1}{g}, {t}: create a tarmogoyf token.\" (it's a {1}{g} lhurgoyf creature with \"tarmogoyf's power is equal to the number of card types among cards in all graveyards and its toughness is equal to that number plus 1"];

    public override Joiner Joiner => Joiner.None;

    // As Caribou Range.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Enchanted]), Binding: "#1"),
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{1}", "{g}"]), new Ir.TapSelf()],
                new Ir.CreateTokens(
                    new Ir.TokenSpec(
                        ["Creature"],
                        ["Lhurgoyf"],
                        ["Green"],
                        Name: "tarmogoyf",
                        ManaCost: "{1}{g}",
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
                                                new(
                                                    [Ir.ObjectKind.Card],
                                                    Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer)))))),
                                    new Ir.SetStats(
                                        ThisCard,
                                        "Toughness",
                                        new Ir.Adjusted(
                                            new Ir.DistinctCount(
                                                "CardTypes",
                                                new Ir.ObjectSelector(
                                                    Ir.Quantifier.All,
                                                    new(
                                                        [Ir.ObjectKind.Card],
                                                        Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))))),
                                            Adjustment: 1))))]),
                    1))));
}
