namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tablet of the Guilds, held whole with what it means.</summary>
/// <exampledoc>Tablet of the Guilds</exampledoc>
[WholeLine]
public class TabletOfTheGuildsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell, if it's at least one of the chosen colors, you gain 1 life for each of the chosen colors it is"];

    // Gain 1 life for each of the two chosen colors the spell is.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]), Binding: "#1")),
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CharacteristicOf(new Ir.Reference("#1", "it", "spell"), "NumberOfTheChosenColors"),
                Ir.Comparison.GreaterOrEqual,
                1),
            new Ir.GainLife(You, new Ir.CharacteristicOf(new Ir.Reference("#1", "it", "spell"), "NumberOfTheChosenColors"))));
}
