namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of War Historian, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>War Historian</exampledoc>
[Fallback]
public class WarHistorianRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature has indestructible as long as it attacked a battle this turn"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, Keywords: [new("Indestructible")]),
        new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["AttackedABattle"]), "ThisTurn"));
}
