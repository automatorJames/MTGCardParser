namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Suspend Aggression, held whole with what it means.</summary>
/// <exampledoc>Suspend Aggression</exampledoc>
[WholeLine]
public class SuspendAggressionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target nonland permanent and the top card of your library. for each of those cards, its owner may play it until the end of their next turn"];

    // Exiles target nonland permanent and top card of your library, then grants each card's owner play permission until end of their next turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Permanent], [Not(CardType.Land)]),
                            Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                            1)])),
            new Ir.ForEachOf(
                new Ir.Lasting(
                    new Ir.Optional(
                        new Ir.PlayCard(
                            new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")),
                            new Ir.Reference(null, "it")),
                        new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))),
                    new Ir.UntilPhase(new("Turn", "End", Player(Ir.PlayerKind.ThatPlayer), true))),
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new())))));
}
