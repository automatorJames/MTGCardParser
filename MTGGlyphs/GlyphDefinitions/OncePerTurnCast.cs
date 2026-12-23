namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permission a permanent gives once during each of its controller's turns: "once during each of your turns, you may cast a creature spell from your graveyard", "… a permanent spell with mana value 2 or less from your graveyard", "… an instant or sorcery spell from your graveyard by sacrificing a creature in addition to paying its other costs", "… an instant or sorcery spell from your hand without paying its mana cost".</summary>
/// <exampledoc>Karador, Ghost Chieftain</exampledoc>
/// <examplecapture>once during each of your turns, you may cast a creature spell from your graveyard</examplecapture>
public class OncePerTurnCast : Glyph
{
    public override Nib[] Nibs => ["once during each of your turns, you may cast", Prop(Spell), Prop(Free), Prop(Using)];

    public CastableSpells Spell { get; set; }

    [Optional]
    [RegexPattern("without paying its mana cost")]
    public bool? Free { get; set; }

    [Optional]
    public OneOf<ByPayingInstead, ByPayingOther, AdditionalCastPayment> Using { get; set; }
}
