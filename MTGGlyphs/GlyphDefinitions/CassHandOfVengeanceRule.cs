namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Cass, Hand of Vengeance, held whole with what it means.</summary>
/// <exampledoc>Cass, Hand of Vengeance</exampledoc>
[Fallback]
public class CassHandOfVengeanceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever cass or another creature you control dies, if it was enchanted or equipped, return any number of aura cards that were attached to it from your graveyard to the battlefield attached to target creature, then attach any number of equipment that were attached to it to that creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Creature],
                    Controller: YouControl,
                    With: [new Ir.QualifierChoice([PermanentDesignation.Enchanted, PermanentDesignation.Equipped])]),
                Binding: "#1"),
            ["Dies"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [CreatureType.Aura],
                        With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it"))],
                        Zone: new("Graveyard", You)),
                    new Ir.Special("AnyNumber"),
                    true,
                    Binding: "#3"),
                new("Battlefield"),
                With: [
                    new Ir.Attach(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CreatureType.Aura],
                                With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it"))],
                                Zone: new("Graveyard", You)),
                            new Ir.Special("AnyNumber"),
                            true,
                            Binding: "#3"),
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2"))]),
            new Ir.Attach(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CreatureType.Equipment], With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it"))]),
                    new Ir.Special("AnyNumber"),
                    true,
                    Binding: "#4"),
                new Ir.Reference("#2", "that creature"))));
}
