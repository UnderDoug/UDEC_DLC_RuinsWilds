namespace XRL.World.ZoneBuilders
{
    public class UD_CaveRoadBuilder : RoadBuilder
    {
        public new bool BuildZone(Zone Z)
        {
            UnityEngine.Debug.Log($"{nameof(RoadBuilder)} for {Z.ZoneID} is {nameof(UD_CaveRoadBuilder)}");
            if (base.BuildZone(Z))
            {
                Z.GetCell(12, 39).getClosestReachableCell().AddObject("Bep");
                return true;
            }
            return false;
        }
    }
}
