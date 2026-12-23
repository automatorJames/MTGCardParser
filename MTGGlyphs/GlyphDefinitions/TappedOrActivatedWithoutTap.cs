namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An artifact being tapped or having another of its abilities activated: "an artifact becomes tapped or a player activates an artifact's ability without {t} in its activation cost".</summary>
/// <exampledoc>Haunting Wind</exampledoc>
/// <examplecapture>an artifact becomes tapped or a player activates an artifact's ability without {t} in its activation cost</examplecapture>
[Dependent]
public class TappedOrActivatedWithoutTap : Glyph
{
    public override Nib[] Nibs => [Prop(Permanent), "becomes tapped or", Prop(Player), "activates", Alt("an artifact's ability", "an ability of enchanted artifact"), "without {t} in its activation cost"];

    public OneOf<EnchantedPermanent, IndefinitePermanent> Permanent { get; set; }
    public WhichPlayer Player { get; set; }
}
