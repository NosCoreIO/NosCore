// The Saint Maria, from Port Alveus to Moritius.
public class SaintMaria : MoritiusShipScript
{
    public SaintMaria()
        : base(TimeSpan.FromSeconds(90))
    {
        Definition = InstanceDefinitionBuilder.Named(0, "moritius-ship-saint-maria", "moritius-ship-saint-maria")
            .WithMapRoom(2650, out _)
            .BoardedOn(6, 22)
            .Build();
    }
}

return new SaintMaria();
