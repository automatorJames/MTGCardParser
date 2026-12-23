namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sea Gate Stormcaller, held whole with what it means.</summary>
/// <exampledoc>Sea Gate Stormcaller</exampledoc>
[WholeLine]
public class SeaGateStormcallerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, copy the next instant or sorcery spell with mana value 2 or less you cast this turn when you cast it. if this creature was kicked, copy that spell twice instead. you may choose new targets for the copies"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Delayed(
            new Ir.SpellCastEvent(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Spell],
                        With: [
                            new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                            new Ir.CharacteristicBound(["ManaValue"], 2, Ir.Comparison.LessOrEqual)]),
                    Binding: "#1"),
                NextThisTurn: true),
            new Ir.Conditional(
                new Ir.WasCastWith(ThisCard, "Kicked"),
                new Ir.CopySpell(new Ir.Reference("#1", "that spell"), 2, true),
                new Ir.CopySpell(new Ir.Reference("#1", "that spell"), NewTargets: true))));
}
