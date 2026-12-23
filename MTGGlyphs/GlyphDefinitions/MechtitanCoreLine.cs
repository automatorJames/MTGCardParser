namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mechtitan Core, held whole with what it means.</summary>
/// <exampledoc>Mechtitan Core</exampledoc>
[WholeLine]
public class MechtitanCoreLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{5}, exile this vehicle and four other artifact creatures and/or vehicles you control: create mechtitan, a legendary 10/10 construct artifact creature token with flying, vigilance, trample, lifelink, and haste that's all colors. when that token leaves the battlefield, return all cards exiled with this vehicle except this card to the battlefield tapped under their owners' control"];

    // Exile it and four others for a 10/10 Mechtitan; when the token leaves, the others return tapped to their owners.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{5}"]),
            new Ir.ActionCost(
                new Ir.Exile(
                    new Ir.Union(
                        [
                            ThisCard,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Artifact],
                                    Controller: YouControl,
                                    With: [new Ir.QualifierChoice([CardType.Creature, CreatureType.Vehicle])]),
                                4,
                                Other: true)])))],
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Artifact", "Creature"],
                    ["Construct"],
                    ["White", "Blue", "Black", "Red", "Green"],
                    10,
                    10,
                    "mechtitan",
                    [new("Flying"), new("Vigilance"), new("Trample"), new("Lifelink"), new("Haste")],
                    Legendary: true),
                1),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.Reference(null, "that token"), ["LeavesTheBattlefield"]),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                        Other: true),
                    new("Battlefield"),
                    true,
                    Player(Ir.PlayerKind.OwnerOf)))));
}
