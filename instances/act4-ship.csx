// The ship to Glacernon. Boarding opens 25 minutes before it sails; the passengers are warned as
// the departure nears, and once it sails the service lands them in their side's citadel.
public class Act4Ship : ShipScript
{
    private const short Captain = 540;
    private const short FabianFrost = 613;

    public Act4Ship()
        : base(TimeSpan.FromMinutes(25))
    {
        Definition = InstanceDefinitionBuilder.Named(0, "act4-ship", "act4-ship")
            .WithMapRoom(148, out _, Captain, FabianFrost)
            .Build();
    }
}

return new Act4Ship();
