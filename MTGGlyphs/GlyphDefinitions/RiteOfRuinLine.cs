namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rite of Ruin, held whole with what it means.</summary>
/// <exampledoc>Rite of Ruin</exampledoc>
[WholeLine]
public class RiteOfRuinLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose an order for artifacts, creatures, and lands. each player sacrifices one permanent of their choice of the first type, sacrifices two of their choice of the second type, then sacrifices three of their choice of the third type"];

    // The order is chosen as the spell resolves: one of the six there are.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChoiceOf(
            [
                InOrder(CardType.Artifact, CardType.Creature, CardType.Land),
                InOrder(CardType.Artifact, CardType.Land, CardType.Creature),
                InOrder(CardType.Creature, CardType.Artifact, CardType.Land),
                InOrder(CardType.Creature, CardType.Land, CardType.Artifact),
                InOrder(CardType.Land, CardType.Artifact, CardType.Creature),
                InOrder(CardType.Land, CardType.Creature, CardType.Artifact),
            ]));

    static Ir.Effect InOrder(params CardType[] types) => Steps(
        [.. types.Select((type, i) => new Ir.Sacrifice(Player(Ir.PlayerKind.EachPlayer), new Ir.ObjectSelector(Ir.Quantifier.Count, new([type]), i + 1)))]);
}
