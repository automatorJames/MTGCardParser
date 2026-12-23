namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of False Dawn, held whole with what it means.</summary>
/// <exampledoc>False Dawn</exampledoc>
[WholeLine]
public class FalseDawnLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, spells and abilities you control that would add colored mana instead add that much white mana. until end of turn, you may spend white mana as though it were mana of any color"];

    // Colored mana you add is white this turn; white may be spent as any color this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Lasting(new Ir.ManaProductionChange(null, You, "{w}", Of: "Color"), new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Lasting(new Ir.SpendManaAsThough(You, "White", "Color"), new Ir.UntilPhase(new("EndOfTurn")))));
}
