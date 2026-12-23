namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Seal of the Guildpact, held whole with what it means.</summary>
/// <exampledoc>Seal of the Guildpact</exampledoc>
[Fallback]
public class SealOfTheGuildpactRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each spell you cast costs {1} less to cast for each of the chosen colors it is"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.CastBy(You, "Cast")])),
            new(["{1}"]),
            "Less",
            "Cast",
            new Ir.CharacteristicOf(new Ir.Reference(null, "it"), "NumberOfTheChosenColors")));
}
