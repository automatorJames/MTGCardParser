namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Arixmethes, Slumbering Isle, held whole with what it means.</summary>
/// <exampledoc>Arixmethes, Slumbering Isle</exampledoc>
[WholeLine]
public class ArixmethesSlumberingIsleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as arixmethes has a slumber counter on it, it's a land. (it's not a creature"];

    // While it has a slumber counter it's a land and isn't a creature (a land added, the creature type removed, as Athreos's "isn't a creature").
    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.BecomesAspect(ThisCard, [CardType.Land], Verb: "Is"),
            new Ir.BecomesAspect(ThisCard, [CardType.Creature], Negated: true, Verb: "Is")),
        new Ir.HasCountersCondition(ThisCard, new("slumber", 1), Tense: "Has"));
}
