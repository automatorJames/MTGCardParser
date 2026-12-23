namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An event a trigger waits for that has a shape of its own, rather than something simply happening to a permanent or a player.</summary>
/// <exampledoc>Dragonborn Champion</exampledoc>
/// <examplecapture>a source you control deals 5 or more damage to a player</examplecapture>
[Dependent]
public class EventSaid : GlyphOneOf
{
    public DealsSoMuchDamage DealsSoMuchDamage { get; set; }
    public IsDealtSoMuchDamage IsDealtSoMuchDamage { get; set; }
    public ActivatesAbility ActivatesAbility { get; set; }
    public TransformsIntoKind TransformsIntoKind { get; set; }
    public BecomesThisFace BecomesThisFace { get; set; }
    public SacrificesThisOrAnother SacrificesThisOrAnother { get; set; }
    public CreatesOrSacrifices CreatesOrSacrifices { get; set; }
    public ExploresCard ExploresCard { get; set; }
    public PhasesInEvent PhasesInEvent { get; set; }
    public ScriesSurveilsOrSearches ScriesSurveilsOrSearches { get; set; }
    public DrawsFirstOrSecondCard DrawsFirstOrSecondCard { get; set; }
    public FirstSpellOfTurnCast FirstSpellOfTurnCast { get; set; }
    public CausesShuffle CausesShuffle { get; set; }
    public SpellOrAbilityRemoves SpellOrAbilityRemoves { get; set; }
    public SomeoneElseControlsIt SomeoneElseControlsIt { get; set; }
    public TapsForSymbol TapsForSymbol { get; set; }
    public ManaOfChosenColorMade ManaOfChosenColorMade { get; set; }
    public TappedOrActivatedWithoutTap TappedOrActivatedWithoutTap { get; set; }
    public CausesItsTrigger CausesItsTrigger { get; set; }
    public EntersUnplayed EntersUnplayed { get; set; }
    public AttacksBlocksOrIsTargeted AttacksBlocksOrIsTargeted { get; set; }
    public AttacksWithOwnedBy AttacksWithOwnedBy { get; set; }
    public ThisMilestone ThisMilestone { get; set; }
    public DamagePreventedFor DamagePreventedFor { get; set; }
    public CardDoes CardDoes { get; set; }
    public YoureDealt YoureDealt { get; set; }
    public DoneDuringTurn DoneDuringTurn { get; set; }
    public AttacksEnchanted AttacksEnchanted { get; set; }
    public IsChampionedWithThis IsChampionedWithThis { get; set; }
    public AbilityMakesChosenMana AbilityMakesChosenMana { get; set; }
    public HasCounters HasCounters { get; set; }
    public YouNextAttack YouNextAttack { get; set; }
    public ControlIsLost ControlIsLost { get; set; }
    public UntapsOrIsLost UntapsOrIsLost { get; set; }
    public ThoseDoThis ThoseDoThis { get; set; }
    public PlaysCardThisWay PlaysCardThisWay { get; set; }
}
