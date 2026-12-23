namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Scythe Specter, held whole with what it means.</summary>
/// <exampledoc>Scythe Specter</exampledoc>
[Fallback]
public class ScytheSpecterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player who discarded a card with the greatest mana value among cards discarded this way loses life equal to that mana value"];

    // With one opponent, theirs is the only card discarded.
    public Ir.IrNode Means => new Ir.LoseLife(
        Player(Ir.PlayerKind.EachOpponent),
        new Ir.CharacteristicOf(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [ThisWayAction.Discarded])),
            "ManaValue"));
}
