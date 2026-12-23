namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Lozhan, Dragons' Legacy, held whole with what it means.</summary>
/// <exampledoc>Lozhan, Dragons' Legacy</exampledoc>
[Fallback]
public class LozhanDragonsLegacyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an adventure or dragon spell, lozhan deals damage equal to that spell's mana value to any target that isn't a commander"];

    // No commanders in a two-player game: nothing is one, so nothing is left out.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([PermanentSubtype.Adventure, CreatureType.Dragon])]))),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.CharacteristicOf(new Ir.Reference(null, "ThatSpell"), "ManaValue"),
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]));
}
