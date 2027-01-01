namespace XRL.World.ZoneBuilders
{
    public class UD_CaveDescendingMouth : IConnectionBuilder
    {
        public bool BuildZone(Zone Z)
            => ConnectionStart(Z, "Cave", "DescendingMouth")
            && ConnectionStart(Z, "Road", "DescendingMouth")
            ;
    }
}
