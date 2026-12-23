namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Devouring Greed, held whole with what it means.</summary>
/// <exampledoc>Devouring Greed</exampledoc>
[WholeLine]
public class DevouringGreedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player loses 2 life plus 2 life for each spirit sacrificed this way. you gain that much life"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LoseLife(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                new Ir.Adjusted(
                    new Ir.Product(
                        2,
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CreatureType.Spirit], [Ir.AffectedThisWay.SacrificedThisWay])))),
                    Adjustment: 2)),
            new Ir.GainLife(You, new Ir.Special("ThatMuch"))));
}
