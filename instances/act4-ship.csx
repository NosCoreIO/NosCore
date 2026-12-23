// The ship to Glacernon. Boarding opens 25 minutes before it sails; the passengers are warned as
// the departure nears, and once it sails the service lands them in their side's citadel.
// The client knows the deck as map 149, drawn on grid 148.
public class Act4Ship : ShipScript
{
    private const short Captain = 540;
    private const short FabianFrost = 613;
    private const short ShownDeck = 149;

    public Act4Ship()
        : base(TimeSpan.FromMinutes(25))
    {
        Definition = InstanceDefinitionBuilder.Named(0, "act4-ship", "act4-ship")
            .WithMapRoom(148, ShownDeck, out _, Captain, FabianFrost)
            .BoardedOn(28, 22, 7, 13)
            .Build();
    }
}

return new Act4Ship();
