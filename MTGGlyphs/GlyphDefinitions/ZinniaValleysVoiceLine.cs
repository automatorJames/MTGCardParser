namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zinnia, Valley's Voice, held whole with what it means.</summary>
/// <exampledoc>Zinnia, Valley's Voice</exampledoc>
[WholeLine]
public class ZinniaValleysVoiceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creature spells you cast gain offspring {2} as you cast them. (you may pay an additional {2} as you cast a creature spell. if you do, when that creature enters, create a 1/1 token copy of it"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Spell], [CardType.Creature], With: [new Ir.CastBy(You, "Cast")])),
            Keywords: [new("Offspring", Cost: new Ir.PayMana(["{2}"]))]));
}
