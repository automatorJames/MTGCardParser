namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Thousand-Year Storm, held whole with what it means.</summary>
/// <exampledoc>Thousand-Year Storm</exampledoc>
[WholeLine]
public class ThousandYearStormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an instant or sorcery spell, copy it for each other instant and sorcery spell you've cast before it this turn. you may choose new targets for the copies"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                Binding: "#1")),
        new Ir.CopySpell(
            new Ir.Reference("#1", "it", "spell"),
            new Ir.Special("YourInstantsAndSorceriesCastBeforeIt"),
            true));
}
