namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spy Network, held whole with what it means.</summary>
/// <exampledoc>Spy Network</exampledoc>
[WholeLine]
public class SpyNetworkLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at target player's hand, the top card of that player's library, and any face-down creatures they control. look at the top four cards of your library, then put them back in any order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1")))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                            1),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], [PermanentDesignation.FaceDown], new(Player(Ir.PlayerKind.ThatPlayer))))])),
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    4)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                new("Library", You, "Top", "AnyOrder"))));
}
