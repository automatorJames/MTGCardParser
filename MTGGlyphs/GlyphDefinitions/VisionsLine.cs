namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Visions, held whole with what it means.</summary>
/// <exampledoc>Visions</exampledoc>
[WholeLine]
public class VisionsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top five cards of target player's library. you may then have that player shuffle that library"];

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
                    5)),
            new Ir.Optional(new Ir.Shuffle(Player(Ir.PlayerKind.ThatPlayer)), You)));
}
