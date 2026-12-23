using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever enchanted player is attacked, you gain 2 life. Each opponent attacking that player does the same" (Curse of Vitality): with two
/// players an opponent attacks the enchanted player only when that is you, in the opponent's turn, and then both do it.
/// </summary>
public static class DoTheSame
{
    public const string Mark = "OpponentsDoTheSame";

    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Sequence { Steps: [var done, OpaqueEffect { Glyph: Mark }] } && ByOpponents(done) is { } same
                ? new Sequence([done, new Conditional(new ItsPhase(new PhaseRef("Turn", Whose: new PlayerSelector(PlayerKind.You)), Negated: true), same)])
                : node)).ToList();

    static Effect ByOpponents(Effect done)
    {
        var opponents = new PlayerSelector(PlayerKind.EachOpponent);
        return done switch
        {
            CreateTokens { Player: null or PlayerSelector { Kind: PlayerKind.You } } create => create with { Player = opponents },
            Draw { Player: PlayerSelector { Kind: PlayerKind.You } } draw => draw with { Player = opponents },
            GainLife { Player: PlayerSelector { Kind: PlayerKind.You } } gain => gain with { Player = opponents },
            _ => null,
        };
    }
}
