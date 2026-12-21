namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"This creature can't attack a player it has already attacked this turn": in a turn with more than one combat, each player only once.</summary>
/// <exampledoc>Port Razer</exampledoc>
/// <examplecapture>this creature can't attack a player it has already attacked this turn</examplecapture>
public class CantAttackSamePlayer : Glyph
{
    public override Nib[] Nibs => ["this creature can't attack a player it has already attacked this turn"];
}
