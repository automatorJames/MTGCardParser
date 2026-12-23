namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Knight of Valor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Knight of Valor</exampledoc>
[Dependent]
public class KnightOfValorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature without flanking blocking this creature gets -1/-1 until end of turn"];

    public Ir.IrNode Means => new Ir.Pump(
        new Ir.ObjectSelector(
            Ir.Quantifier.Each,
            new([CardType.Creature], With: [new Ir.HasKeywords(["Flanking"], true), new Ir.InCombatWith(ThisCard, "Blocking")])),
        -1,
        -1,
        Duration: new Ir.UntilPhase(new("EndOfTurn")));
}
