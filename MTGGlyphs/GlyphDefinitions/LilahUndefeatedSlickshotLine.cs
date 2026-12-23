namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lilah, Undefeated Slickshot, held whole with what it means.</summary>
/// <exampledoc>Lilah, Undefeated Slickshot</exampledoc>
[WholeLine]
public class LilahUndefeatedSlickshotLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a multicolored instant or sorcery spell from your hand, exile that spell instead of putting it into your graveyard as it resolves. if you do, it becomes plotted. (you may cast it as a sorcery on a later turn without paying its mana cost"];

    // That spell is exiled and plotted as it resolves.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [Colorfulness.Multicolored],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.CastFrom(new("Hand", You))]))),
        new Ir.Replacement(
            new Ir.ObjectEvent(new Ir.Reference(null, "that spell"), ["ResolvesIntoGraveyard"]),
            Steps(
                new Ir.Exile(new Ir.Reference(null, "it")),
                new Ir.BecomesAspect(new Ir.Reference(null, "it"), [PermanentDesignation.Plotted], Verb: "Becomes"))));
}
