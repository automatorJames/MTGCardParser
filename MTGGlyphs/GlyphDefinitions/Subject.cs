namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Who or what does something: a target's controller or owner ("target creature's owner", "the owner of target nonland permanent"), a target or several ("x target creatures"), a target with others related to it ("target creature and all other creatures with the same name as that creature"), a targeted card outside the battlefield ("target instant or sorcery card in your graveyard"), a target that may be a spell or a permanent ("target spell or permanent"), the enchanted permanent, a group of permanents ("white creatures", "all creatures", "each player", "each creature without flying", "each other attacking creature", "each creature you control with a +1/+1 counter on it", "untapped creatures you control", "other goblins you control"), every one dealt damage already ("each creature dealt damage this way"), cards in a zone ("cards in graveyards", "creature cards in your graveyard", "each creature card in your hand"), a player ("you", "each opponent", "that creature's controller", "a player with ten or more poison counters", "the player with the most life", "each player who controls a white creature"), two players each on their own ("you and target opponent each"), you with your permanents ("you and permanents you control"), the card itself, "this spell", "this creature" in reminder text, something named earlier ("it", "they", "he", "she", "that creature", "that dragon", "that token", "each of them", "that source", "the blocking creature"), a spell picked by order ("the next spell you cast this turn"), spells of a kind ("creature spells you cast", as in "creature spells you cast have convoke"), a soulbond pair ("both creatures"), a permanent's or a group's activated abilities ("its activated abilities", "activated abilities of artifacts"), any one permanent of a kind ("a creature with menace"), or, last of all, a legend's short name before its verb ("akroma gets +1/+0"). The first alternative that matches wins, so longer ones go first.</summary>
/// <exampledoc>Ancestral Recall</exampledoc>
/// <examplecapture>target player</examplecapture>
[Dependent]
[YieldsTo(typeof(LibrarySearcher))]
public class Subject : GlyphOneOf
{
    public ThatPlayerOrController ThatPlayerOrController { get; set; }
    public ActivatedAbilitiesOf ActivatedAbilities { get; set; }
    public ActivatedAbilitiesOfGroup GroupActivatedAbilities { get; set; }
    public TargetsController TargetsController { get; set; }
    public RoleOfTarget RoleOfTarget { get; set; }
    public TargetSpellOrPermanent TargetSpellOrPermanent { get; set; }
    public TargetSpell TargetSpell { get; set; }

    public TargetCardInZone TargetCardInZone { get; set; }
    public ObjectAndOthers ObjectAndOthers { get; set; }
    public PermanentPair PermanentPair { get; set; }

    public SpecificTarget SpecificTarget { get; set; }
    public CountedTargets CountedTargets { get; set; }
    public OrdinalSpellCast OrdinalSpellCast { get; set; }
    public SpellsCast SpellsCast { get; set; }

    public EachSpellCast EachSpellCast { get; set; }
    public EnchantedPermanent EnchantedPermanent { get; set; }
    public PlayerWithCounters PlayerWithCounters { get; set; }
    public PlayerWithMost PlayerWithMost { get; set; }
    public PlayersWho PlayersWho { get; set; }
    public EachToldApart EachToldApart { get; set; }
    public YouAndPlayerEach YouAndPlayerEach { get; set; }
    public YouAndPermanents YouAndPermanents { get; set; }
    public EachPlayerOtherThan EachPlayerOtherThan { get; set; }
    public WhichPlayer? Player { get; set; }
    public This This { get; set; }
    public PlayerReference PlayerReference { get; set; }
    public ThisSpell ThisSpell { get; set; }
    public ThisCreature ThisCreature { get; set; }
    public AllPermanents AllPermanents { get; set; }
    public EachControlledPermanent EachControlled { get; set; }
    public PairedCreatures PairedCreatures { get; set; }
    public EachOf EachOf { get; set; }
    public ThosePlayers ThosePlayers { get; set; }
    public EachCardInZone EachCardInZone { get; set; }
    public EachDamagedObject EachDamaged { get; set; }
    public EachObject EachObject { get; set; }
    public EachPermanents EachPermanents { get; set; }
    public OtherPermanents OtherPermanents { get; set; }
    public CardsInZoneGroup CardsInZone { get; set; }
    public Permanents Permanents { get; set; }
    public ThatCard ThatCard { get; set; }
    public ThatCreatureOfType ThatCreatureOfType { get; set; }
    public ThatToken ThatToken { get; set; }
    public ThatSource ThatSource { get; set; }
    public CombatantInEvent Combatant { get; set; }
    public It It { get; set; }
    public They They { get; set; }
    public PersonalPronoun PersonalPronoun { get; set; }
    public IndefinitePermanent IndefinitePermanent { get; set; }
    public ShortNameSubject ShortName { get; set; }
}
