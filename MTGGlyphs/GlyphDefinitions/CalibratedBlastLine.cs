namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Calibrated Blast, held whole with what it means.</summary>
/// <exampledoc>Calibrated Blast</exampledoc>
[WholeLine]
public class CalibratedBlastLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal cards from the top of your library until you reveal a nonland card. put the revealed cards on the bottom of your library in a random order. when you reveal a nonland card this way, ", Nib.This, " deals damage equal to that card's mana value to any target"];

    // The target is chosen after the reveal.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.RevealUntil(
                You,
                "Reveal",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)]), Binding: "#1"))),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], [Ir.AffectedThisWay.RevealedThisWay], Zone: new("Library", You))),
                new("Library", You, "Bottom", "RandomOrder")),
            new Ir.WhenDone(
                You,
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.Reference(null, "that card"), "ManaValue"),
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]),
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                    "Revealed"))));
}
