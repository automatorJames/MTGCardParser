using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever this creature attacks a player, exile all cards from that player's hand, then they draw that many cards" (Elder Brain),
/// "whenever one or more Warriors you control attack a player, target creature that player controls becomes a Coward" (Gornog, the Red
/// Reaper), "whenever a creature attacks one of your opponents, that player loses 1 life" (Calculating Lich): the player attacked. It had
/// been the one whose creature attacks. So it is where the effect, not the trigger, speaks of the player attacked: "whenever Jurin attacks, each
/// creature you control attacking a player gets +1/+0 until end of turn for each creature that player controls" (Jurin, Leading the Charge).
/// </summary>
public static class AttackedPlayer
{
    static readonly Regex _they = new(@"\bthey draw\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is TriggeredAbility { Trigger: ObjectEvent { Events: ["AttacksAPlayer" or "AttacksAnOpponent"] } } triggered
                ? triggered with { If = Attacked(triggered.If, text), Effect = Attacked(triggered.Effect, text) }
                : node is Pump { Objects: ObjectSelector { Filter.With: { } with }, PerEach: not null } pump && with.Any(x => x is InCombatWith { Other: PlayerSelector { Kind: PlayerKind.AnyPlayer }, Relation: nameof(CombatRelation.Attacking) })
                ? pump with { PerEach = Attacked(pump.PerEach, text) }
                : node)).ToList();

    static T Attacked<T>(T said, string text) where T : IrNode =>
        said is null ? null : (T)SelfReferenceRepair.Rewrite(said, x => x switch
        {
            PlayerSelector { Kind: PlayerKind.ThatPlayer } or Reference { Binding: null, Text: "that player" or "that player's" } => new PlayerSelector(PlayerKind.DefendingPlayer),
            Draw { Player: Self } draw when _they.IsMatch(text ?? "") => draw with { Player = new PlayerSelector(PlayerKind.DefendingPlayer) },
            _ => x,
        });
}
