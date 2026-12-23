namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A flashback cost less by a commander's mana value: "this spell costs {x} less to cast this way, where x is the greatest mana value of a commander you own on the battlefield or in the command zone".</summary>
/// <exampledoc>Visions of Glory</exampledoc>
/// <examplecapture>this spell costs {x} less to cast this way, where x is the greatest mana value of a commander you own on the battlefield or in the command zone</examplecapture>
public class CheaperByCommander : Glyph
{
    public override Nib[] Nibs => ["this spell costs {x} less to cast this way, where x is", Prop(Value)];

    public CommandersManaValue Value { get; set; }
}
