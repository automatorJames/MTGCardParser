namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Reincarnation, held whole with what it means.</summary>
/// <exampledoc>Reincarnation</exampledoc>
[WholeLine]
public class ReincarnationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature. when that creature dies this turn, return a creature card from its owner's graveyard to the battlefield under the control of that creature's owner"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")]),
            new Ir.Lasting(
                new Ir.Delayed(
                    new Ir.ObjectEvent(new Ir.Reference("#1", "that creature"), ["Dies"]),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                Zone: new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))),
                            1),
                        new("Battlefield"),
                        UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "that creature's")))),
                new Ir.ThisTurn())));
}
