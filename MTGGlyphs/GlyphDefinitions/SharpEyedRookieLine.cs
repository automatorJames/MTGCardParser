namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sharp-Eyed Rookie, held whole with what it means.</summary>
/// <exampledoc>Sharp-Eyed Rookie</exampledoc>
[WholeLine]
public class SharpEyedRookieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control enters, if its power is greater than this creature's power or its toughness is greater than this creature's toughness, put a +1/+1 counter on this creature and investigate. (create a clue token. it's an artifact with \"{2}, sacrifice this token: draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        Steps(new Ir.PutCounters(ThisCard, new("+1/+1", 1)), new Ir.KeywordAction([new("Investigate")])),
        new Ir.Or(
            [
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Power"),
                    Ir.Comparison.Greater,
                    new Ir.CharacteristicOf(ThisCard, "Power")),
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Toughness"),
                    Ir.Comparison.Greater,
                    new Ir.CharacteristicOf(ThisCard, "Toughness"))]));
}
