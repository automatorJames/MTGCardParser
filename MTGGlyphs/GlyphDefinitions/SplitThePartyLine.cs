namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Split the Party, held whole with what it means.</summary>
/// <exampledoc>Split the Party</exampledoc>
[WholeLine]
public class SplitThePartyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target player. return half the creatures they control to their owner's hand, rounded up"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                new Ir.Scaled(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.ThatPlayer))))),
                    "Half",
                    "Up"),
                Binding: "#2"),
            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")))));
}
