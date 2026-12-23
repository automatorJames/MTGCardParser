namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mirror of Fate, held whole with what it means.</summary>
/// <exampledoc>Mirror of Fate</exampledoc>
[WholeLine]
public class MirrorOfFateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice this artifact: choose up to seven face-up exiled cards you own. exile all the cards from your library, then put the chosen cards on top of your library"];

    // Up to seven face-up exiled cards become your library.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [PermanentDesignation.FaceUp], Zone: new("Exile", You)),
                        7,
                        true)]),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Library", You)))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Chosen])),
                new("Library", You, "Top"))));
}
