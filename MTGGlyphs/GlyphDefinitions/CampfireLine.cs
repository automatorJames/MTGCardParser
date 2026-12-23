namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Campfire, held whole with what it means.</summary>
/// <exampledoc>Campfire</exampledoc>
[WholeLine]
public class CampfireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, exile this artifact: put all commanders you own from the command zone and from your graveyard into your hand. then shuffle your graveyard into your library"];

    // Without a commander: read as "{2}, {t}, exile this artifact: shuffle your graveyard into your library.".
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Exile(ThisCard))],
        new Ir.ShuffleInto(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))),
            new("Library", You)));
}
