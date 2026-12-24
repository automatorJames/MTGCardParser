namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tahngarth's Glare, held whole with what it means.</summary>
/// <exampledoc>Tahngarth's Glare</exampledoc>
[WholeLine]
public class TahngarthsGlareLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top three cards of target opponent's library, then put them back in any order. that player looks at the top three cards of your library, then puts them back in any order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Ir.Position.Top],
                        Zone: new("Library", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                    3)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                new("Library", Player(Ir.PlayerKind.ThatPlayer), "Top", "AnyOrder")),
            new Ir.LookAt(
                new Ir.Reference("#1", "that player"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3)),
            new Ir.PlayerDoes(
                new Ir.Reference("#1", "that player"),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                    new("Library", null, "Top", "AnyOrder")))));
}
