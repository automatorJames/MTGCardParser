namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Beamsplitter Mage, held whole with what it means.</summary>
/// <exampledoc>Beamsplitter Mage</exampledoc>
[WholeLine]
public class BeamsplitterMageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an instant or sorcery spell that targets only this creature, if you control one or more other creatures that spell could target, choose one of those creatures. copy that spell. the copy targets the chosen creature"];

    // One copy, targeting one chosen other creature of yours the spell could target.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.Targeting(ThisCard, "Only")]))),
        new Ir.CopySpell(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            ForEachTarget: new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature], Controller: YouControl), 1)));
}
