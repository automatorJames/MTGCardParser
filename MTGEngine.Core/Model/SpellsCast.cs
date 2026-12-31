namespace MTGEngine.Core;

public static class SpellsCast
{
    /// <summary>
    /// A spell as it was cast: "if you've cast a noncreature spell this turn" is about the spell, not about what its card is where it lies now. An adventure
    /// is an instant or sorcery spell of a creature card, and one whose creature half was cast from exile since is still that for its first casting.
    /// </summary>
    public static GameObject AsCast(this GameState state, SpellCast cast)
    {
        if (cast.Item.Spell is not { } id || (state.Object(id) is { Zone: Zone.Stack } there ? there : state.LastOnStackOf(id) ?? state.Object(id) ?? state.LastKnownOf(id)) is not { } spell)
            return null;
        return spell switch
        {
            { Transformed: false, Card.Back: { } half } when cast.Half => spell with { Card = half, FrontFace = spell.Card, Transformed = true },
            { Transformed: true, FrontFace: { } front } when !cast.Half => spell with { Card = front, FrontFace = null, Transformed = false },
            _ => spell,
        };
    }
}
