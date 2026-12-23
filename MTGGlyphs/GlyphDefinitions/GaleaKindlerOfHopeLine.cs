namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Galea, Kindler of Hope, held whole with what it means.</summary>
/// <exampledoc>Galea, Kindler of Hope</exampledoc>
[WholeLine]
public class GaleaKindlerOfHopeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast aura and equipment spells from the top of your library. when you cast an equipment spell this way, it gains \"when this equipment enters, attach it to target creature you control"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    With: [new Ir.QualifierChoice([CreatureType.Aura, CreatureType.Equipment])])))],
                    new("Library", You, "Top"))),
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [CreatureType.Equipment], With: [new Ir.CastFrom(new("Library", You, "Top"))]))),
                new Ir.GrantAbility(
                    new Ir.Reference(null, "it"),
                    new Ir.TriggeredAbility(
                        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                        new Ir.Attach(
                            ThisCard,
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl))))))]);
}
