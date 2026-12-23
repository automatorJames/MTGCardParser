namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ashling, the Limitless, held whole with what it means.</summary>
/// <exampledoc>Ashling, the Limitless</exampledoc>
[WholeLine]
public class AshlingTheLimitlessLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["elemental permanent spells you cast from your hand gain evoke {4} as you cast them. (if you cast a spell for its evoke cost, it's sacrificed when it enters"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Spell],
                    [CreatureType.Elemental, CardType.Permanent],
                    With: [new Ir.CastFrom(new("Hand", You)), new Ir.CastBy(You, "Cast")])),
            Keywords: [new("Evoke", Cost: new Ir.PayMana(["{4}"]))]));
}
