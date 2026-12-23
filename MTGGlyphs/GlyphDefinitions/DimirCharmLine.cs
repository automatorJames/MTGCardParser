namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dimir Charm, held whole with what it means.</summary>
/// <exampledoc>Dimir Charm</exampledoc>
[WholeLine]
public class DimirCharmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• look at the top three cards of target player's library. put one back and the rest into that player's graveyard"];

    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Ir.Position.Top],
                        Zone: new("Library", new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                    3,
                    Binding: "#2")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))]),
                    1),
                new("Library", new Ir.Reference("#1", "that player"), "Top")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Graveyard", new Ir.Reference("#1", "that player")))));
}
