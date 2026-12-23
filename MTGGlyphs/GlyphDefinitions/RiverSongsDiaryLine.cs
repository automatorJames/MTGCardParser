namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of River Song's Diary, held whole with what it means.</summary>
/// <exampledoc>River Song's Diary</exampledoc>
[WholeLine]
public class RiverSongsDiaryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if there are four or more cards exiled with this artifact, choose one of them at random. you may cast it without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Ir.Manner.AtRandom],
                            With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                            Zone: new("Exile")),
                        1,
                        Binding: "#1")]),
            new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "it"), Free: true), You)),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)], Zone: new("Exile")))),
            Ir.Comparison.GreaterOrEqual,
            4));
}
