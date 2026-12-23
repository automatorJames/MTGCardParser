namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Glava, Five-Advents Mage, held whole with what it means.</summary>
/// <exampledoc>Glava, Five-Advents Mage</exampledoc>
[Fallback]
public class GlavaFiveAdventsMageRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a permanent spell with {x} in its mana cost or activate an ability with {x} in its activation cost that isn't a mana ability, you may have the value of x become 5"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CardType.Permanent], With: [new Ir.ManaCostHas("{x}")]))),
                new Ir.PlayerAction(
                    You,
                    "Activate",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Ability], [Not(AbilityKindWord.Mana), new("XCost", Vocabulary: "AbilityKindWord")])))]),
        new Ir.Optional(
            new Ir.DoubleX(new Ir.ObjectSelector(Ir.Quantifier.Those, new([new("SpellOrAbility", "CopiedSpell")])), 5),
            You));
}
