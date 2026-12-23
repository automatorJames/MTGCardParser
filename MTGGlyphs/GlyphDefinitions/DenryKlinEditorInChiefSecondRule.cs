namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Denry Klin, Editor in Chief, held whole with what it means.</summary>
/// <exampledoc>Denry Klin, Editor in Chief</exampledoc>
[Fallback]
public class DenryKlinEditorInChiefSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a nontoken creature you control enters, if denry klin has counters on it, put the same number of each kind of counter on that creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [Not(TokenWord.Token)], YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.MoveCounters(new(null, new Ir.Special("All")), ThisCard, new Ir.Reference("#1", "it"), true),
        new Ir.HasCountersCondition(ThisCard, new(null, null), Tense: "Has"));
}
