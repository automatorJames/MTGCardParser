namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Erayo, Soratami Ascendant // Erayo's Essence, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Erayo, Soratami Ascendant // Erayo's Essence</exampledoc>
[Fallback]
public class ErayoSoratamiAscendantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever the fourth spell of a turn is cast, flip erayo"];

    // The fourth spell among every player's this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], [SpellOrdinal.Fourth, new("ThisTurnByAnyone", Vocabulary: "SpellTurnScope")]))),
        new Ir.KeywordAction([new("Flip")], Objects: ThisCard));
}
