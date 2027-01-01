using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// The standing rules that keep a player from activating abilities, mana abilities among them: "players can cast spells and activate
/// abilities only during their own turns" (City of Solitude), "your opponents can't cast spells or activate abilities of artifacts,
/// creatures, or enchantments" (Grand Abolisher). A payment asks them of each permanent it would tap for mana.
/// </summary>
static class AbilitiesBarred
{
    /// <summary>The objects whose mana abilities <paramref name="player"/> may not activate now; null where there is no such rule.</summary>
    public static Predicate<GameObject> ForMana(GameState state, PlayerId player)
    {
        if (Characteristics.ActiveStatics(state).Any(x => x.Effect is PlayOnlyWhen { Abilities: true, When: "OwnTurn" } only && state.ActivePlayer != player
            && Resolver.Players(state, only.Player, x.Source.Controller, x.Source.Id).Contains(player)))
            return _ => true;
        var barred = Characteristics.Restricting(state).Where(x => x.Ability.Effect is CantPlay { OrActivate: AbilitiesOf { Sources: ObjectSelector { Filter.Zone: null }, NonMana: false } } rule
            && Characteristics.Holds(state, x.Ability.While, x.Source) && Resolver.Players(state, rule.Player, x.Source.Controller, x.Source.Id).Contains(player)).ToList();
        return barred.Count == 0 ? null : source => barred.Any(x => Filters.Matches(state, ((ObjectSelector)((AbilitiesOf)((CantPlay)x.Ability.Effect).OrActivate).Sources).Filter, source, x.Source.Controller, x.Source.Id));
    }
}
