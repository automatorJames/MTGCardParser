namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Unbound Flourishing, held whole with what it means.</summary>
/// <exampledoc>Unbound Flourishing</exampledoc>
[Fallback]
public class UnboundFlourishingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a permanent spell with a mana cost that contains {x}, double the value of x"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], [CardType.Permanent], With: [new Ir.ManaCostHas("{x}")]))),
        new Ir.DoubleX(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell]))));
}
