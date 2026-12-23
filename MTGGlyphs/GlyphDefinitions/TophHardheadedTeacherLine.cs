namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Toph, Hardheaded Teacher, held whole with what it means.</summary>
/// <exampledoc>Toph, Hardheaded Teacher</exampledoc>
[WholeLine]
public class TophHardheadedTeacherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast a spell, earthbend 1. if that spell is a lesson, put an additional +1/+1 counter on that land. (target land you control becomes a 0/0 creature with haste that's still a land. put a +1/+1 counter on it. when it dies or is exiled, return it to the battlefield tapped"];

    // The earthbent land (what earthbend acted on) gets one more counter when the spell cast is a lesson; the reminder's counter is earthbend's own.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]))),
        Steps(
            new Ir.KeywordAction([new("Earthbend", 1)]),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference(null, "that spell"), [new("Lesson", "SpellSubtype")]),
                new Ir.PutCounters(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CardType.Land])), new("+1/+1", 1)))));
}
