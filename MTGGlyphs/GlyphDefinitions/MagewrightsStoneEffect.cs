namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Magewright's Stone, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Magewright's Stone</exampledoc>
[Dependent]
public class MagewrightsStoneEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["untap target creature that has an activated ability with {t} in its cost"];

    // Untaps target creature with a {T} activated ability (AbilityPresence.TapActivatedAbility).
    public Ir.IrNode Means => new Ir.Untap(
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new([CardType.Creature], [new("TapActivatedAbility", Vocabulary: "AbilityPresence")]),
            Binding: "#1"));
}
