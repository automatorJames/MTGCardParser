namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Spells of a kind a player may cast, and from where: "a spell with mana value 3 or less from your hand", "an instant or sorcery spell from among them", "any number of spells from among them", "up to two spells from among the exiled cards", "an instant or sorcery spell from that player's graveyard", "an artifact spell from your hand with mana value 4 or less".</summary>
/// <exampledoc>Sram's Expertise</exampledoc>
/// <examplecapture>a spell with mana value 3 or less from your hand</examplecapture>
[Dependent]
public class CastableSpells : Glyph
{
    public override Nib[] Nibs => [Prop(Quantity), Prop(Qualifier), Plural("spell"), Prop(With), Prop(From), Prop(Narrowed)];

    public OneOf<UpToCount, Quantity?> Quantity { get; set; }
    [Optional]
    public OneOf<ManyOf<TargetQualifier>, TargetQualifier, CompoundOf<QualifierWords>> Qualifier { get; set; }
    [Optional]
    public WithQualifier With { get; set; }
    [Optional]
    public OneOf<CastFrom?, FromAmongCards?, FromAmongOwned, CastableFrom> From { get; set; }
    /// <summary>"From your hand with mana value 4 or less": said after where it is.</summary>
    [Optional]
    public WithQualifier Narrowed { get; set; }
}
