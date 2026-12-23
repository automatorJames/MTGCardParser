namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Nathan Drake, Treasure Hunter, held whole with what it means.</summary>
/// <exampledoc>Nathan Drake, Treasure Hunter</exampledoc>
[Fallback]
public class NathanDrakeTreasureHunterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may spend mana as though it were mana of any color to cast spells you don't own or to activate abilities of permanents you control but don't own"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.SpendManaAsThough(
                You,
                AsThough: "Color",
                For: [
                    new(
                        "Cast",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Spell], With: [new Ir.OwnedByController(true)]))),
                    new(
                        "Activate",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Permanent], Controller: YouControl, With: [new Ir.OwnedByController(true)])))]),
            You));
}
