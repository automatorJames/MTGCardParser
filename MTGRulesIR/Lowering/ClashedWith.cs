using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Clash with an opponent. If you win, gain control of enchanted creature. Otherwise, that player gains control of enchanted creature"
/// (Captivating Glance), "if you win, creatures that player controls don't untap during the player's next untap step" (Pollen Lullaby): the
/// opponent clashed with. It had been whose end step it is, or who cast the spell. ("Target player discards two cards. Otherwise, that player
/// discards a card", Pulling Teeth, has its own player, bound already.)
/// </summary>
public static class ClashedWith
{
    static readonly Regex _clash = new(@"\bclash with an opponent\b.*\bthat player\b", RegexOptions.IgnoreCase | RegexOptions.Singleline);

    public static List<Ability> Restore(List<Ability> abilities, string text) => !_clash.IsMatch(text ?? "") ? abilities
        : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Reference { Binding: null, Text: "that player" or "that player's" } or PlayerSelector { Kind: PlayerKind.ThatPlayer } => new PlayerSelector(PlayerKind.EachOpponent),
            _ => node,
        })).ToList();
}
