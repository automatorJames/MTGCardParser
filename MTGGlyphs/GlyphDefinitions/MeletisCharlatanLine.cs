namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Meletis Charlatan, held whole with what it means.</summary>
/// <exampledoc>Meletis Charlatan</exampledoc>
[WholeLine]
public class MeletisCharlatanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{u}, {t}: the controller of target instant or sorcery spell copies it. that player may choose new targets for the copy"];

    // The copy's controller (the spell's controller) is not represented.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{u}"]), new Ir.TapSelf()],
        new Ir.CopySpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                Binding: "#1"),
            NewTargets: true,
            Controller: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "it"))));
}
