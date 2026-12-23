namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Master of the Wild Hunt, held whole with what it means.</summary>
/// <exampledoc>Master of the Wild Hunt</exampledoc>
[WholeLine]
public class MasterOfTheWildHuntLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: tap all untapped wolf creatures you control. each wolf tapped this way deals damage equal to its power to target creature. that creature deals damage equal to its power divided as its controller chooses among any number of those wolves"];

    // MasterOfTheWildHuntRule2; the wolf damage is divided by you rather than the target's controller.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.Tap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], [CreatureType.Wolf, TapState.Untapped], YouControl))),
            new Ir.DealDamage(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Those,
                    new([CardType.Creature], [CreatureType.Wolf, Ir.AffectedThisWay.TappedThisWay]),
                    Binding: "#1"),
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference(null, "its"), "Power"),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"))]),
            new Ir.DealDamage(
                new Ir.Reference("#2", "that creature"),
                [new(new Ir.CharacteristicOf(new Ir.Reference("#2", "its"), "Power"), new Ir.Reference("#1", "those wolves"))],
                "AsYouChoose")));
}
