namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Short names for the pieces that nearly every <see cref="ICardSpecific.Means"/> is made of. A vocabulary member stands for its own <see cref="Ir.Term"/> or <see cref="Ir.Qualifier"/>, and a number for a <see cref="Ir.Quantity"/>.</summary>
public static class IrWords
{
    /// <summary>The player whose card it is.</summary>
    public static Ir.PlayerSelector You => new(Ir.PlayerKind.You);

    /// <summary>The card itself.</summary>
    public static Ir.Self ThisCard => new();

    /// <summary>"You control", of objects.</summary>
    public static Ir.Controlled YouControl => new(You);

    /// <summary>"Nonland", "that isn't legendary": objects without the quality.</summary>
    public static Ir.Qualifier Not(Enum quality) => new(quality.ToString(), true, quality.GetType().Name);

    public static Ir.PlayerSelector Player(Ir.PlayerKind kind) => new(kind);

    /// <summary>A clause that does nothing here: one about other opponents, where there is one.</summary>
    public static Ir.AbilityGroup Nothing => new([]);

    /// <summary>Steps done one after another.</summary>
    public static Ir.Sequence Steps(params Ir.Effect[] steps) => new(steps);
}
