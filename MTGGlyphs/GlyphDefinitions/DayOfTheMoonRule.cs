namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Day of the Moon, held whole with what it means.</summary>
/// <exampledoc>Day of the Moon</exampledoc>
[Fallback]
public class DayOfTheMoonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i, ii, iii — choose a creature card name, then goad all creatures with a name chosen for this enchantment"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1, 2, 3],
        Steps(
            new Ir.ChooseEffect(You, ["CreatureCardName"]),
            new Ir.KeywordAction(
                [new("Goad")],
                Objects: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], With: [new Ir.OfChosen("AnyNameChosenForIt")])))));
}
