using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "For each player, choose friend or foe. Each friend returns a creature card from their graveyard to their hand. Each foe sacrifices a
/// creature of their choice" (Virtus's Maneuver): of the two players, you first and then the opponent, you choose which of the two things is theirs.
/// </summary>
public static class FriendsAndFoes
{
    public const string Mark = "ChooseFriendOrFoe", Friend = "friend", Foe = "foe";

    static readonly string[] _theirs = ["they", "their", "them", "that player", "that player's"];

    public static List<Ability> Restore(List<Ability> abilities)
    {
        if (abilities is not [var choose, var first, var second] || EffectOf(choose) is not OpaqueEffect { Glyph: Mark }
            || EffectOf(first) is not { } friend || EffectOf(second) is not { } foe || !Names(friend, Friend) || !Names(foe, Foe))
            return abilities;
        Effect For(PlayerKind player) => new ChoiceOf([Of(friend, player), Of(foe, player)]);
        return [new SpellAbility(new Sequence([For(PlayerKind.You), For(PlayerKind.EachOpponent)]))];
    }

    static bool Names(Effect effect, string which)
    {
        var named = false;
        SelfReferenceRepair.Rewrite(effect, node =>
        {
            named |= node is PlayerSelector { Binding: { } binding } && binding == which;
            return node;
        });
        return named;
    }

    // (What a player does is said as they see it: "their graveyard" is yours there, whoever you are.)
    static Effect Of(Effect effect, PlayerKind player) => effect is PlayerDoes { Player: PlayerSelector { Binding: Friend or Foe } } does
        ? does with { Player = new PlayerSelector(player), Effect = Of(does.Effect, PlayerKind.You) }
        : (Effect)SelfReferenceRepair.Rewrite(effect, node => node switch
    {
        PlayerSelector { Binding: Friend or Foe } => new PlayerSelector(player),
        PlayerSelector { Kind: PlayerKind.ThatPlayer } => new PlayerSelector(player),
        Reference { Text: { } text } when _theirs.Contains(text) => new PlayerSelector(player),
        _ => node,
    });

    static Effect EffectOf(Ability ability) => ability switch
    {
        SpellAbility spell => spell.Effect,
        EffectLine line => line.Effect,
        _ => null,
    };
}
