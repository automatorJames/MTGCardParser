namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Boltbender, held whole with what it means.</summary>
/// <exampledoc>Boltbender</exampledoc>
[Fallback]
public class BoltbenderRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature is turned face up, you may choose new targets for any number of other spells and/or abilities"];

    // New targets may be the old ones, so each may be left as it is.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["IsTurnedFaceUp"]),
        new Ir.ChangeTargets(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([StackAbilityKind.SpellActivatedOrTriggeredAbility]), Other: true)));
}
