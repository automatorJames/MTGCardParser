namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Expert-Level Safe, held whole with what it means.</summary>
/// <exampledoc>Expert-Level Safe</exampledoc>
[WholeLine]
public class ExpertLevelSafeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}: you and target opponent each secretly choose 1, 2, or 3. then those choices are revealed. if they match, sacrifice this artifact and put all cards exiled with it into their owners' hands. otherwise, exile the top card of your library face down"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"]), new Ir.TapSelf()],
        Steps(
            new Ir.SecretNumbers(Min: 1, Max: 3, Match: true),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.Sacrifice(You, ThisCard),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                        new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "it"))))),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        1),
                    Manner: "FaceDown"))));
}
