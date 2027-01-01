namespace MTGEngine.Core;

/// <summary>
/// "You may look at cards exiled with this creature" (Kheru Mind-Eater, Bane Alley Broker, Grimoire Thief): whoever controls it knows the cards
/// exiled face down with it, also those another player exiled ("that player exiles a card from their hand face down") or a former controller did.
/// </summary>
public sealed partial class Game
{
    void LookAtWhatIsExiledWith()
    {
        List<(PlayerId Player, ObjectId Card)> seen = null;
        foreach (var link in State.ExileLinkList)
            if (State.Object(link.Card) is { Zone: Zone.Exile, FaceDown: true } hidden && hidden.ZoneChangeCount == link.CardZoneChanges
                && State.Object(link.Source) is { Zone: Zone.Battlefield } holder && !hidden.IsKnownTo(holder.Controller)
                && ExileLinks.Of(State, holder.Id).Contains(link) && Characteristics.AbilitiesOf(State, holder).Any(LetsItBeSeen))
                (seen ??= []).Add((holder.Controller, hidden.Id));
        foreach (var of in seen?.GroupBy(x => x.Player, x => x.Card) ?? [])
            Emit(new Revealed([.. of.Distinct()], of.Key));
    }

    /// <summary>"You may look at cards exiled with …", or "… and you may play lands and cast spells from among those cards", which CardDefinition keeps as the permission alone.</summary>
    static bool LetsItBeSeen(Ability ability) => ability switch
    {
        EffectLine { Effect: Optional { Effect: LookAt look } } => ExiledWithThis(look.What),
        StaticAbility { Effect: MayPlayFrom play } => ExiledWithThis(play.Among),
        _ => false,
    };
}
