namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Astarion's Thirst, held whole with what it means.</summary>
/// <exampledoc>Astarion's Thirst</exampledoc>
[Fallback]
public class AstarionsThirstRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put x +1/+1 counters on a commander creature you control, where x is the power of the creature exiled this way"];

    // Without a commander: read as "exile target creature. put x +1/+1 counters on a commander you control, where x is the power of the creature exiled this way.".
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.LetVariable(
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Permanent], [new("Commander", Vocabulary: "PermanentDesignation")], YouControl),
                    Binding: "#2"),
                new("+1/+1", new Ir.Variable("X"))),
            "X",
            new Ir.CharacteristicOf(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [Ir.AffectedThisWay.ExiledThisWay])),
                "Power")));
}
