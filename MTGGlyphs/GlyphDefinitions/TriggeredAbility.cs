namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A triggered ability whose trigger condition isn't a modelled event frame: "whenever a player taps a land for mana, {this} deals 1 damage to that player", "when you cast this spell, exile target artifact, enchantment, or land", "whenever you gain life, …"; possibly only while a condition holds ("whenever you attack while creatures you control have total power 8 or greater, …"). The trigger is typed where it can be - casting this spell or a player event - which bounds it at the first comma, so the effect can be a multi-comma sequence; anything else takes the text up to the last comma before the effect. Tried after the specific trigger frames.</summary>
/// <exampledoc>Manabarbs</exampledoc>
/// <examplecapture>whenever a player taps a land for mana, {this} deals 1 damage to that player</examplecapture>
[YieldsTo(typeof(Glyph), typeof(InterveningIfTrigger), typeof(ThreeStepSequence))]
public class TriggeredAbility : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), Prop(Condition), Prop(During), Prop(While), ",", Prop(Effect)];

    public OneOf<CastingThisSpell, DiscardingThisCard, LastCounterIsRemoved, PlayerAttacksPlaneswalkers, DamageDealtToPlayer, EventSaid, PlayerEvent, DynamicGlyph> Condition { get; set; }

    /// <summary>"Whenever you sacrifice a permanent during your turn, …".</summary>
    [Optional]
    public DuringTurn During { get; set; }
    /// <summary>"Whenever you attack while creatures you control have total power 8 or greater, …": only while that holds.</summary>
    [Optional]
    public WhileCondition While { get; set; }
    public DynamicGlyph Effect { get; set; }
}
