namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Feather, Radiant Arbiter, held whole with what it means.</summary>
/// <exampledoc>Feather, Radiant Arbiter</exampledoc>
[WholeLine]
public class FeatherRadiantArbiterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a noncreature spell that targets only feather, you may choose any number of other creatures that spell could target and pay {2} for each of those creatures. if you do, for each of those creatures, copy that spell. the copy targets that creature. (copies of permanent spells become tokens"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], [Not(CardType.Creature)], With: [new Ir.Targeting(ThisCard, "Only")]))),
        new Ir.CopySpell(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            ForEachTarget: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]), Other: true),
            PerCopy: new Ir.PayMana(["{2}"])));
}
