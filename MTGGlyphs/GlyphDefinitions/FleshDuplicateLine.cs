namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Flesh Duplicate, held whole with what it means.</summary>
/// <exampledoc>Flesh Duplicate</exampledoc>
[WholeLine]
public class FleshDuplicateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have this creature enter as a copy of any creature on the battlefield, except it has vanishing 3 if that creature doesn't have vanishing. (a permanent with vanishing 3 enters with three time counters on it. at the beginning of your upkeep, remove a time counter from it. when the last is removed, sacrifice it"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Battlefield"))),
                "EntersAs",
                Exceptions: [
                    new Ir.Conditional(
                        new Ir.HasKeywordsCondition(new Ir.Reference(null, "it"), ["Vanishing"], true),
                        new Ir.Pump(new Ir.Reference(null, "it"), Keywords: [new("Vanishing", 3)]))]),
            You));
}
