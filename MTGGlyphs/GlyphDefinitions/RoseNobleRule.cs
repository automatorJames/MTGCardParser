namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rose Noble, held whole with what it means.</summary>
/// <exampledoc>Rose Noble</exampledoc>
[Fallback]
public class RoseNobleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a doctor spell or creature spell with doctor's companion, draw a card"];

    // Every card with doctor's companion is a creature.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [new Ir.QualifierChoice([CreatureType.Doctor, new("Doctor's companion", Vocabulary: "Keyword")])]))),
        new Ir.Draw(You, 1));
}
