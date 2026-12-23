namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Struggle for Project Purity, held whole with what it means.</summary>
/// <exampledoc>Struggle for Project Purity</exampledoc>
[WholeLine]
public class StruggleForProjectPuritySecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• enclave — whenever a player attacks you with one or more creatures, that player gets twice that many rad counters"];

    // As the Sieges.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Delayed(
            new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "AttacksYou"),
            new Ir.PutCounters(Player(Ir.PlayerKind.ThatPlayer), new("rad", new Ir.Product(new Ir.Special("ThatMany"), 2)))));
}
