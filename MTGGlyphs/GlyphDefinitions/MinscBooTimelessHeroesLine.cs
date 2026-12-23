namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Minsc &amp; Boo, Timeless Heroes, held whole with what it means.</summary>
/// <exampledoc>Minsc &amp; Boo, Timeless Heroes</exampledoc>
[WholeLine]
public class MinscBooTimelessHeroesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−2]: sacrifice a creature. when you do, minsc & boo deals x damage to any target, where x is that creature's power. if the sacrificed creature was a hamster, draw x cards"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -2,
        Steps(
            new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1")),
            new Ir.WhenDone(
                You,
                new Ir.LetVariable(
                    Steps(
                        new Ir.DealDamage(
                            ThisCard,
                            [new(new Ir.Variable("X"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]),
                        new Ir.Conditional(
                            new Ir.IsKind(new Ir.Reference("#1", "the sacrificed creature"), [CreatureType.Hamster]),
                            new Ir.Draw(You, new Ir.Variable("X")))),
                    "X",
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature", "creature"), "Power")))));
}
