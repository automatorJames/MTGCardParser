namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dimensional Breach, held whole with what it means.</summary>
/// <exampledoc>Dimensional Breach</exampledoc>
[WholeLine]
public class DimensionalBreachLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all permanents. for as long as any of those cards remain exiled, at the beginning of each player's upkeep, that player returns one of the exiled cards they own to the battlefield"];

    // Every permanent exiled, each player returning one of theirs each upkeep.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent]), Binding: "#1")),
            new Ir.Lasting(
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.ThatPlayer),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                                    Zone: new("Exile", Player(Ir.PlayerKind.ThatPlayer))),
                                1),
                            new("Battlefield")))),
                new Ir.RestOfGame())));
}
