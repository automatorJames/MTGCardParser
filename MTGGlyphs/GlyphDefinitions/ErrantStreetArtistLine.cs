namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Errant, Street Artist, held whole with what it means.</summary>
/// <exampledoc>Errant, Street Artist</exampledoc>
[WholeLine]
public class ErrantStreetArtistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{u}, {t}: copy target spell you control that wasn't cast. you may choose new targets for the copy"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{u}"]), new Ir.TapSelf()],
        new Ir.CopySpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Spell],
                    Controller: YouControl,
                    With: [
                        new Ir.Satisfying(
                            new Ir.WasCast(new Ir.Reference(null, "it"), Player(Ir.PlayerKind.AnyPlayer), Negated: true))]),
                Binding: "#1"),
            NewTargets: true));
}
