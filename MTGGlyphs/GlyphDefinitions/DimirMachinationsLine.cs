namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dimir Machinations, held whole with what it means.</summary>
/// <exampledoc>Dimir Machinations</exampledoc>
[WholeLine]
public class DimirMachinationsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top three cards of target player's library. exile any number of those cards, then put the rest back in any order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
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
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "those cards"))]),
                    new Ir.Special("AnyNumber"))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", new Ir.Reference("#1", "that player"), "Top", "AnyOrder"))));
}
