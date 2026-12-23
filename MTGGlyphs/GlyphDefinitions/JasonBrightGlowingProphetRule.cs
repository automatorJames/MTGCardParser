namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Jason Bright, Glowing Prophet, held whole with what it means.</summary>
/// <exampledoc>Jason Bright, Glowing Prophet</exampledoc>
[Fallback]
public class JasonBrightGlowingProphetRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a zombie or mutant you control dies, if its power was different from its base power, draw a card"];

    // Different power is a nonzero difference from base power (its power as it last was on the battlefield).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    Controller: YouControl,
                    With: [new Ir.QualifierChoice([CreatureType.Zombie, CreatureType.Mutant])]),
                Binding: "#1"),
            ["Dies"]),
        new Ir.Draw(You, 1),
        new Ir.CompareCount(
            new Ir.Arithmetic(
                new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Power"),
                "Difference",
                new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "BasePower")),
            Ir.Comparison.Greater,
            0));
}
