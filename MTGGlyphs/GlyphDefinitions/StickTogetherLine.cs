namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stick Together, held whole with what it means.</summary>
/// <exampledoc>Stick Together</exampledoc>
[WholeLine]
public class StickTogetherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player chooses a party from among creatures they control, then sacrifices the rest. (to choose a party, choose up to one each of cleric, rogue, warrior, and wizard"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachPlayer),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], [CreatureType.Cleric], new(new Ir.Reference(null, "they"))),
                        1,
                        true,
                        Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], [CreatureType.Rogue], new(new Ir.Reference(null, "they"))),
                        1,
                        true,
                        Binding: "#2"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], [CreatureType.Warrior], new(new Ir.Reference(null, "they"))),
                        1,
                        true,
                        Binding: "#3"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], [CreatureType.Wizard], new(new Ir.Reference(null, "they"))),
                        1,
                        true,
                        Binding: "#4")]),
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(Ir.Provenance.Chosen)])))));
}
