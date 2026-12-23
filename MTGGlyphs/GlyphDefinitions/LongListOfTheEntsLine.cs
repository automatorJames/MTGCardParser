namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Long List of the Ents, held whole with what it means.</summary>
/// <exampledoc>Long List of the Ents</exampledoc>
[WholeLine]
public class LongListOfTheEntsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i, ii, iii, iv, v, vi — note a creature type that hasn't been noted for this saga. when you next cast a creature spell of that type this turn, that creature enters with an additional +1/+1 counter on it"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1, 2, 3, 4, 5, 6],
        Steps(
            new Ir.NoteCreatureType(),
            new Ir.Delayed(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CardType.Creature], With: [new Ir.OfChosen("OfTheChosenType")])),
                    NextThisTurn: true),
                new Ir.EntersBattlefield(
                    new Ir.Reference(null, "that creature"),
                    With: [new Ir.PutCounters(null, new("+1/+1", 1, true))]))));
}
