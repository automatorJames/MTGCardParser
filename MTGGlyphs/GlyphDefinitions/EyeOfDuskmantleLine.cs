namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eye of Duskmantle, held whole with what it means.</summary>
/// <exampledoc>Eye of Duskmantle</exampledoc>
[WholeLine]
public class EyeOfDuskmantleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may play lands and cast spells from among cards in your graveyard you've surveilled this turn. if you cast a spell this way, you pay life equal to its mana value rather than paying its mana cost"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MayPlayFrom(
            You,
            [
                new(
                    "Play",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], [new("SurveilledThisTurn", Vocabulary: "History")]))),
                new(
                    "Cast",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [new("SurveilledThisTurn", Vocabulary: "History")])))],
            new("Graveyard", You),
            Using: new Ir.PayLife(new Ir.CharacteristicOf(new Ir.Reference(null, "its"), "ManaValue"))));
}
