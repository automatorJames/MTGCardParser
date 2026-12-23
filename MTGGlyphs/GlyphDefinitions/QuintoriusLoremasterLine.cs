namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Quintorius, Loremaster, held whole with what it means.</summary>
/// <exampledoc>Quintorius, Loremaster</exampledoc>
[WholeLine]
public class QuintoriusLoremasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{r}{w}, {t}, sacrifice a spirit: choose target card exiled with quintorius. you may cast that card this turn without paying its mana cost. if that spell would be put into a graveyard, put it on the bottom of its owner's library instead"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{1}", "{r}", "{w}"]),
            new Ir.TapSelf(),
            new Ir.ActionCost(new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Spirit]))))],
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                        Binding: "#1")]),
            new Ir.Lasting(
                new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "that card"), Free: true), You),
                new Ir.ThisTurn()),
            new Ir.Replacement(
                new Ir.ObjectEvent(new Ir.Reference("#1", "that spell"), ["IsPutIntoAGraveyard"]),
                new Ir.ChangeZone(
                    new Ir.Reference("#1", "it"),
                    new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")), "Bottom")))));
}
