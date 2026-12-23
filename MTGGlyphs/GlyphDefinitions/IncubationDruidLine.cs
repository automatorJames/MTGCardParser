namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Incubation Druid, held whole with what it means.</summary>
/// <exampledoc>Incubation Druid</exampledoc>
[WholeLine]
public class IncubationDruidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add one mana of any type that a land you control could produce. if this creature has a +1/+1 counter on it, add three mana of that type instead"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.AddMana(
                [
                    new Ir.ManaChoice(
                        1,
                        "AnyTypeCouldProduce",
                        Producer: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl)))]),
            new Ir.Conditional(
                new Ir.HasCountersCondition(ThisCard, new("+1/+1", 1), Tense: "Has"),
                new Ir.Instead(
                    new Ir.AddMana(
                        [
                            new Ir.ManaChoice(
                                3,
                                "AnyTypeCouldProduce",
                                Producer: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl)))])))));
}
