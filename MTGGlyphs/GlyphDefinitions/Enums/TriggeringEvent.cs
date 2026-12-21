namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The event whose triggers a trigger-doubler (Panharmonicon, Teysa Karlov) counts: "entering the battlefield" or "entering", "dying", or "attacking", as in "if a permanent entering causes a triggered ability of a permanent you control to trigger".</summary>
public enum TriggeringEvent
{
    // "If a legendary permanent or an artifact entering or leaving the battlefield causes …" (Gandalf the White).
    [RegexPattern("entering or leaving the battlefield")]
    EnteringOrLeaving,

    [RegexPattern("entering the battlefield", "entering")]
    Entering,

    [RegexPattern("dying")]
    Dying,

    [RegexPattern("attacking")]
    Attacking,

    // "If a player drawing a card causes …" (Krang, the All-Powerful).
    [RegexPattern("drawing a card")]
    Drawing,

    // "If you gaining life causes …" (Dr. Beverly Crusher).
    [RegexPattern("gaining life")]
    GainingLife,

    // "If a creature you control dealing combat damage to a player causes …" (Felix Five-Boots).
    [RegexPattern("dealing combat damage to a player")]
    DealingCombatDamageToAPlayer,

    // "If a creature you control being dealt damage causes …" (Wayta, Trainer Prodigy).
    [RegexPattern("being dealt damage")]
    BeingDealtDamage,

    // "If turning a face-down permanent face up causes …" (Panoptic Projektor): the permanent turned face up.
    [RegexPattern("being turned face up")]
    TurningFaceUp,

    // "If you casting or copying an instant or sorcery spell causes …" (Veyran, Voice of Duality): the spell cast or copied.
    [RegexPattern("being cast or copied")]
    CastingOrCopying
}
