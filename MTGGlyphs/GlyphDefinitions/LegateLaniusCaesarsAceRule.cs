namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Legate Lanius, Caesar's Ace, held whole with what it means.</summary>
/// <exampledoc>Legate Lanius, Caesar's Ace</exampledoc>
[Fallback]
public class LegateLaniusCaesarsAceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["decimate — when legate lanius enters, each opponent sacrifices a tenth of the creatures they control of their choice, rounded up"];

    // As Pox.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Decimate",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.ThatPlayer))),
                    new Ir.Scaled(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.ThatPlayer))))),
                        "ATenth",
                        "Up")))));
}
