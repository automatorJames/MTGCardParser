namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Winds of Abandon, held whole with what it means.</summary>
/// <exampledoc>Winds of Abandon</exampledoc>
[WholeLine]
public class WindsOfAbandonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target creature you don't control. for each creature exiled this way, its controller searches their library for a basic land card. those players put those cards onto the battlefield tapped, then shuffle"];

    // As Krenko's Buzzcrusher, and each of them when overloaded.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1")),
            new Ir.ForEachOf(
                new Ir.SearchLibrary(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")),
                    "Library",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(Qualifiers: [Supertype.Basic, CardType.Land], Zone: new("Library")),
                            1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Battlefield"),
                        true,
                        Player(Ir.PlayerKind.OwnerOf)),
                    Ending: new Ir.Shuffle()),
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Creature], [Ir.AffectedThisWay.ExiledThisWay]))))));
}
