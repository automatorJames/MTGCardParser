namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player being dealt damage, the damage said first, as a trigger's event: "combat damage is dealt to you".</summary>
/// <exampledoc>Risona, Asari Commander</exampledoc>
/// <examplecapture>combat damage is dealt to you</examplecapture>
[Dependent]
public class DamageDealtToPlayer : Glyph
{
    public override Nib[] Nibs => [Prop(Kind), "damage is dealt to", Prop(Player)];

    [Optional]
    public DamageKind? Kind { get; set; }

    public OneOf<PlayerOrPermanent, WhichPlayer?> Player { get; set; }
}
