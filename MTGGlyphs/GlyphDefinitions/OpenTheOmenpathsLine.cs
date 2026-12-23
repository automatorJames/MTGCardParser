namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Open the Omenpaths, held whole with what it means.</summary>
/// <exampledoc>Open the Omenpaths</exampledoc>
[WholeLine]
public class OpenTheOmenpathsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• add two mana of any one color and two mana of any other color. spend this mana only to cast creature or enchantment spells"];

    // 'any other color' not enforced.
    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.AddMana([new Ir.ManaChoice(2, "AnyOneColor")]),
            new Ir.AddMana([new Ir.ManaChoice(2, "AnyOneColor")]),
            new Ir.ManaRestriction(
                "OnlyFor",
                [
                    new(
                        "Cast",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Creature, CardType.Enchantment])])))])));
}
