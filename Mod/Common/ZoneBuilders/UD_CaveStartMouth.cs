namespace XRL.World.ZoneBuilders
{
    public class UD_CaveStartMouth : IConnectionBuilder
    {
        public bool BuildZone(Zone Z)
            => ConnectionStart(Z, "Cave")
            ;
    }
}
