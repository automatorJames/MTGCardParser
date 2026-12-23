namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spiteful Repossession, held whole with what it means.</summary>
/// <exampledoc>Spiteful Repossession</exampledoc>
[WholeLine]
public class SpitefulRepossessionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals damage to each opponent who controls more lands than you equal to the difference. then create a number of treasure tokens equal to the damage dealt this way"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Land], Controller: new(Player(Ir.PlayerKind.EachOpponent))))),
                Ir.Comparison.Greater,
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))),
            Steps(
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.Arithmetic(
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Land], Controller: new(Player(Ir.PlayerKind.EachOpponent))))),
                                "Minus",
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land], Controller: YouControl)))),
                            Player(Ir.PlayerKind.EachOpponent))]),
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), new Ir.Special("ThatMany")))));
}
