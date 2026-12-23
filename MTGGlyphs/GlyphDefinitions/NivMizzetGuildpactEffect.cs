namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Niv-Mizzet, Guildpact, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Niv-Mizzet, Guildpact</exampledoc>
/// <examplecapture>it deals x damage to any target, target player draws x cards, and you gain x life, where x is the number of different color pairs among permanents you control that are exactly two colors</examplecapture>
[Dependent]
public class NivMizzetGuildpactEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it deals x damage to any target, target player draws x cards, and you gain x life, where x is the number of different color pairs among permanents you control that are exactly two colors"];

    // X damage, X cards for a target player, X life, X the distinct color pairs among your two-colored permanents.
    public Ir.IrNode Means => new Ir.LetVariable(
        Steps(
            new Ir.DealDamage(
                ThisCard,
                [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#2"))]),
            new Ir.Draw(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#3"), new Ir.Variable("X")),
            new Ir.GainLife(You, new Ir.Variable("X"))),
        "X",
        new Ir.DistinctCount(
            "ColorPair",
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Permanent], [new("ExactlyTwo", Vocabulary: "ColorCount")], YouControl))));
}
