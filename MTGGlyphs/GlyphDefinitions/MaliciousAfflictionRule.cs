namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Malicious Affliction, held whole with what it means.</summary>
/// <exampledoc>Malicious Affliction</exampledoc>
[Fallback]
public class MaliciousAfflictionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["morbid — when you cast this spell, if a creature died this turn, you may copy ", Nib.This, " and may choose a new target for the copy"];

    // Copying {this} on cast is copying the spell cast (CopiedSpell It), as in "you may copy it"; then the copy's target may change.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Morbid",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["Cast"]),
            Steps(
                new Ir.Optional(new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.It]))), You),
                new Ir.Optional(
                    new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([RetargetedObject.TheCopy]))),
                    You)),
            new Ir.Happened(new Ir.NamedEvent("CreatureDied"), "ThisTurn")));
}
