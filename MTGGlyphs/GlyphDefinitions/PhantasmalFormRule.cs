namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Phantasmal Form, held whole with what it means.</summary>
/// <exampledoc>Phantasmal Form</exampledoc>
[Fallback]
public class PhantasmalFormRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, up to two target creatures each have base power and toughness 3/3, gain flying, and become blue illusions in addition to their other colors and types"];

    // Allosaurus Shepherd's lasting base P/T and creature type, with flying and blue in addition, on up to two targets.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            Steps(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, true, Binding: "#1"),
                    BaseStats: new(3, 3)),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, true, Binding: "#1"),
                    Keywords: [new("Flying")]),
                new Ir.BecomesAspect(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, true, Binding: "#1"),
                    [CreatureType.Illusion, ManaColor.Blue],
                    true,
                    Verb: "BecomesA")),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
