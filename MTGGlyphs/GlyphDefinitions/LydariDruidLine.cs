namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lydari Druid, held whole with what it means.</summary>
/// <exampledoc>Lydari Druid</exampledoc>
[WholeLine]
public class LydariDruidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters, for each land on the battlefield, choose a basic land type at random. those lands become the land types chosen this way. (this effect lasts indefinitely"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.ForEachOf(
            new Ir.ChoiceOf(
                [
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [LandType.Plains], Verb: "Becomes"),
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [LandType.Island], Verb: "Becomes"),
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [LandType.Swamp], Verb: "Becomes"),
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [LandType.Mountain], Verb: "Becomes"),
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [LandType.Forest], Verb: "Becomes")],
                "AtRandom"),
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land])))));
}
