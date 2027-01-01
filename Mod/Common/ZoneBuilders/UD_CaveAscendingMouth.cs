namespace XRL.World.ZoneBuilders
{
    public class UD_CaveAscendingMouth : IConnectionBuilder
    {
        public bool BuildZone(Zone Z)
            => ConnectionStart(Z, "Cave", "AscendingMouth")
            && ConnectionStart(Z, "Road", "AscendingMouth")
            ;
    }
}
