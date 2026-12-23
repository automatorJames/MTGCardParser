namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An object sharing a characteristic with another, as a state: "it has the same name as that card", "it has the same mana value as the revealed card", "it has the same name as a permanent".</summary>
/// <exampledoc>Jester's Scepter</exampledoc>
/// <examplecapture>it has the same name as that card</examplecapture>
[Dependent]
public class SharesCharacteristicWith : Glyph
{
    public override Nib[] Nibs => [Prop(Subject), Prop(Negated), Alt("has", "have"), "the same", Prop(Characteristic), "as", Prop(Other)];

    public PermanentPhrase Subject { get; set; }
    /// <summary>"If it doesn't have the same name as …".</summary>
    [RegexPattern("(?:doesn't|don't)")]
    public bool Negated { get; set; }

    public SharedCharacteristic Characteristic { get; set; }
    public OneOf<ThatCardPhrase, ThatCard, HandledObject, IndefinitePermanent, SharedWith> Other { get; set; }
}
