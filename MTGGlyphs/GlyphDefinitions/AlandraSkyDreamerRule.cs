namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Alandra, Sky Dreamer, held whole with what it means.</summary>
/// <exampledoc>Alandra, Sky Dreamer</exampledoc>
[Fallback]
public class AlandraSkyDreamerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you draw your fifth card each turn, alandra and drakes you control each get +x/+x until end of turn, where x is the number of cards in your hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "DrawsFifthCardEachTurn"),
        new Ir.LetVariable(
            new Ir.Pump(
                new Ir.Union(
                    [ThisCard, new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Drake], Controller: YouControl))]),
                new Ir.Variable("X"),
                new Ir.Variable("X"),
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            "X",
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))));
}
