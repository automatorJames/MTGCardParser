namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tromokratis, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tromokratis</exampledoc>
[Fallback]
public class TromokratisRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "can't be blocked unless all creatures defending player controls block it"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            ThisCard,
            ["BeBlocked"],
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature]),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.DefendingPlayer)))))),
            Modifiers: ["Except"]));
}
