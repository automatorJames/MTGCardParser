namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Mana that wasn't spent on a spell or ability: "no colored mana was spent to cast it", "{c} wasn't spent to cast it".</summary>
/// <exampledoc>Void Mirror</exampledoc>
/// <examplecapture>no colored mana was spent to cast it</examplecapture>
[Dependent]
public class ManaNotSpent : Glyph
{
    public override Nib[] Nibs => [Prop(Mana), Prop(Use)];

    public OneOf<NoColoredMana, ManaCostNot> Mana { get; set; }

    public SpellPaidFor Use { get; set; }
}
