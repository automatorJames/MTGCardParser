namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Hooded Horror, held whole with what it means.</summary>
/// <exampledoc>Hooded Horror</exampledoc>
[Fallback]
public class HoodedHorrorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't be blocked as long as defending player controls the most creatures or is tied for the most"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            ThisCard,
            ["BeBlocked"],
            If: new Ir.CompareControl(
                Player(Ir.PlayerKind.DefendingPlayer),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])),
                "MostOrTied",
                Player(Ir.PlayerKind.EachOtherPlayer))));
}
