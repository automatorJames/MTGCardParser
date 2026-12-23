namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Devastating Mastery, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Devastating Mastery</exampledoc>
[Fallback]
public class DevastatingMasteryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if the {2}{w}{w} cost was paid, an opponent chooses up to two nonland permanents they control and returns them to their owner's hand"];

    // When cast for its {2}{W}{W} alternative cost, an opponent returns up to two nonland permanents they control to hand.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.WasCastWith(ThisCard, "Alternative"),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Permanent], [Not(CardType.Land)], YouControl),
                        2,
                        true),
                    new("Hand")))));
}
