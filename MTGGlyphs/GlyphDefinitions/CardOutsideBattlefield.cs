namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A card (or cards) or spell in a zone other than the battlefield: "card from your graveyard", "cards in a graveyard", "cards from a single graveyard", "card with mana value 3 or less from your graveyard", "card with power 2 or less from your graveyard", "card of the chosen type from your graveyard", "card of an opponent's choice from your graveyard", "cards from target player's graveyard", "card at random from your graveyard", "card an opponent owns from exile" (exile has no owner word), one of a player's zones ("card from your hand or graveyard"), a zone named just before ("card from it", after "look at target opponent's hand"), optionally followed by a with-qualifier or when it got there ("card in your graveyard that was put there from the battlefield this turn", "land card in a graveyard that was milled this turn"), or what it isn't ("card in a graveyard other than a basic land card").</summary>
/// <exampledoc>Argivian Archaeologist</exampledoc>
/// <examplecapture>card from your graveyard</examplecapture>
[Dependent]
public class CardOutsideBattlefield : Glyph
{
    public override Nib[] Nibs => [Plural(Alt("card", "spell")), Prop(Bound), Prop(AtRandom), Prop(Owner), Opt(Alt("in", "from")), Prop(Zone), Prop(Narrowed)];

    [Optional]
    public OneOf<ManaValueLimit, WithQualifier, ChosenAspect?, ChosenBy?, OtherThanBasicLand> Bound { get; set; }
    [Optional]
    [RegexPattern("at random")]
    public bool? AtRandom { get; set; }
    [Optional]
    public ControlledBy Owner { get; set; }
    public OneOf<PlayersZone, PlayersZones, NonBattlefieldZone?, It> Zone { get; set; }
    [Optional]
    public OneOf<WithQualifier, PutThereRecently, MilledRecently, OtherThanBasicLand, ExiledWithSource> Narrowed { get; set; }
}

 