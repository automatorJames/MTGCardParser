namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rhystic Scrying, held whole with what it means.</summary>
/// <exampledoc>Rhystic Scrying</exampledoc>
[WholeLine]
public class RhysticScryingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw three cards. then if any player pays {2}, discard three cards"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Draw(You, 3),
            new Ir.Optional(
                new Ir.PayCost(new Ir.PayMana(["{2}"]), Player(Ir.PlayerKind.AnyPlayer)),
                Player(Ir.PlayerKind.AnyPlayer)),
            new Ir.Conditional(new Ir.OutcomeCondition(Player(Ir.PlayerKind.AnyPlayer), "Did"), new Ir.Discard(You, 3))));
}
