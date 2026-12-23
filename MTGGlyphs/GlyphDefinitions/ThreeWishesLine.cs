namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Three Wishes, held whole with what it means.</summary>
/// <exampledoc>Three Wishes</exampledoc>
[WholeLine]
public class ThreeWishesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top three cards of your library face down. you may look at those cards for as long as they remain exiled. until your next turn, you may play those cards. at the beginning of your next upkeep, put any of those cards you didn't play into your graveyard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#1"),
                Manner: "FaceDown"),
            new Ir.Optional(new Ir.LookAt(You, new Ir.Reference("#1", "those cards"), true), You),
            new Ir.MayPlayFrom(
                You,
                [new("Play", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])))],
                new("Exile"),
                Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true)),
                Among: new Ir.Reference("#1", "those cards")),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You, true)),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))],
                            Zone: new("Exile"))),
                    new("Graveyard", You)))));
}
