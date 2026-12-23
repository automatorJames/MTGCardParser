namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Boreal Outrider, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Boreal Outrider</exampledoc>
/// <examplecapture>if {s} of any of that spell's colors was spent to cast it, that creature enters with an additional +1/+1 counter on it</examplecapture>
[Dependent]
public class BorealOutriderEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if {s} of any of that spell's colors was spent to cast it, that creature enters with an additional +1/+1 counter on it"];

    // A creature cast with snow mana of its colors enters with a +1/+1 counter.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.ManaSpent(1, new Ir.Reference(null, "that spell"), "SnowOfItsColors"),
        new Ir.EntersBattlefield(new Ir.Reference(null, "that creature"), With: [new Ir.PutCounters(null, new("+1/+1", 1, true))]));
}
