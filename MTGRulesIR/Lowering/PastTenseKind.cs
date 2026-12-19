using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When this artifact is put into a graveyard from the battlefield, if it was a creature, return this card to its owner's
/// hand" (Weatherseed Totem, Old-Growth Troll, Avacyn's Collar, Slayer's Plate, Overgrowth Elemental, Taborax): "was a"
/// lowered as a tenseless kind check, so the card in the graveyard, no longer a creature, was judged instead of the
/// permanent as it last was. Where the line says "was a"/"was an" and never "is a"/"is an", a kind check without
/// qualifiers is a past-tense one.
/// </summary>
public static class PastTenseKind
{
    static readonly Regex _was = new(@"\b(it|that creature|that permanent|that card|the creature|this creature|this artifact|this permanent) was (not )?an? ", RegexOptions.IgnoreCase);
    static readonly Regex _is = new(@"\b(it|that creature|that permanent|that card|the creature|this creature|this artifact|this permanent) is (not )?an? ", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_was.IsMatch(text) || _is.IsMatch(text))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is IsKind { Qualified: null } kind ? new ObjectIs(kind.Object, kind.Kinds, kind.Negated, "Was") : node)).ToList();
    }
}
