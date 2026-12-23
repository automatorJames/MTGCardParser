namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rat King, Verminister, held whole with what it means.</summary>
/// <exampledoc>Rat King, Verminister</exampledoc>
[WholeLine]
public class RatKingVerministerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice three rats: return target creature card and all other cards with the same name as that card from your graveyard to the battlefield tapped"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.TapSelf(),
            new Ir.ActionCost(new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Count, new([CreatureType.Rat]), 3)))],
        new Ir.ChangeZone(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                        Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that card"))],
                            Zone: new("Graveyard", You)),
                        Other: true)]),
            new("Battlefield"),
            true));
}
