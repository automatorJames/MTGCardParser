namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Twelfth Doctor, held whole with what it means.</summary>
/// <exampledoc>The Twelfth Doctor</exampledoc>
[WholeLine]
public class TheTwelfthDoctorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the first spell you cast from anywhere other than your hand each turn has demonstrate. (when you cast that spell, you may copy it. if you do, choose an opponent to also copy it. a copy of a permanent spell becomes a token"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [SpellOrdinal.First, SpellTurnScope.EachTurn, CastFrom.AnywhereButHand],
                    With: [new Ir.CastBy(You, "Cast")])),
            Keywords: [new("Demonstrate")]));
}
