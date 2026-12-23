namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Open Communications, held whole with what it means.</summary>
/// <exampledoc>Open Communications</exampledoc>
[WholeLine]
public class OpenCommunicationsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["beam me up {2}{u} (you may cast this card from your graveyard for {2}{u} if you also return a creature you control to its owner's hand. then exile this spell"];

    // Cast from the graveyard for a cost and exiled after: flashback by another name.
    public Ir.IrNode Means => new Ir.KeywordLine(
        [
            new(
                "Flashback",
                Cost: new Ir.CompoundCost(
                    [
                        new Ir.PayMana(["{2}", "{u}"]),
                        new Ir.ActionCost(
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([CardType.Creature], Controller: YouControl),
                                    Binding: "#1"),
                                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))))]))]);
}
