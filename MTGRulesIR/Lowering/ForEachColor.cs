using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "For each color, return up to one target card of that color from your graveyard to your hand": five steps, one for
/// each color in the order white, blue, black, red, green, each with a target of its own that is of that color.
/// </summary>
public static class ForEachColor
{
    static readonly string[] _colors = ["White", "Blue", "Black", "Red", "Green"];

    public static List<Ability> Restore(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is ForEachOf { Effect: { } effect, Count: CountOf { Of: OpaqueSelector { Text: "color", Glyph: var glyph } } } && glyph.StartsWith("CountedThing", StringComparison.Ordinal)
                && NodeWalker.Nodes(effect).OfType<OfChosen>().Any(IsThatColor)
                ? new Sequence(_colors.Select(color => (Effect)SelfReferenceRepair.Rewrite(effect, inner =>
                    inner is ObjectFilter { With: { } with } filter && with.Any(IsThatColor)
                        ? filter with
                        {
                            Qualifiers = [.. filter.Qualifiers ?? [], new Qualifier(color, Vocabulary: "ManaColor")],
                            With = with.Where(x => !IsThatColor(x)).ToList() is { Count: > 0 } rest ? rest : null,
                        }
                        : inner)).ToList())
                : node)).ToList();

    static bool IsThatColor(IrNode node) => node is OfChosen { Characteristic: "OfThatColor" };
}
