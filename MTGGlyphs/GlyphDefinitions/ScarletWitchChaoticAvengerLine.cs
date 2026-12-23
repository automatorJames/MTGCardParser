namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scarlet Witch, Chaotic Avenger, held whole with what it means.</summary>
/// <exampledoc>Scarlet Witch, Chaotic Avenger</exampledoc>
[WholeLine]
public class ScarletWitchChaoticAvengerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever scarlet witch deals combat damage to a player, look at the top two cards of your library, then exile them face down. then you may cast a hero or noncreature spell from among cards exiled with scarlet witch without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    2)),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    2),
                Manner: "FaceDown"),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land)],
                            With: [
                                new Ir.Related(Ir.Relation.ExiledWith, ThisCard),
                                new Ir.QualifierChoice([CreatureType.Hero, Not(CardType.Creature)])],
                            Zone: new("Exile")),
                        1),
                    Free: true),
                You)));
}
