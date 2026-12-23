namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Firesong and Sunspeaker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Firesong and Sunspeaker</exampledoc>
[Fallback]
public class FiresongAndSunspeakerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a white instant or sorcery spell causes you to gain life,", Nib.This, "deals 3 damage to target creature or player"];

    // A white instant or sorcery gaining you life sets off 3 damage to a creature or player.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    [ManaColor.White],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])])),
            ["CausesYouToGainLife"]),
        new Ir.DealDamage(
            ThisCard,
            [new(3, new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature, PlayerIdentity.Player])))]));
}
