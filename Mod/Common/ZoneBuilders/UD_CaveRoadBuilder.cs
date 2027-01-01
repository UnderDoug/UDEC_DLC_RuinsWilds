using System.Linq;

namespace XRL.World.ZoneBuilders
{
    public class UD_CaveRoadBuilder : RoadBuilder
    {
        public new bool BuildZone(Zone Z)
        {
            UnityEngine.Debug.Log($"{nameof(RoadBuilder)} for {Z.ZoneID} is {nameof(UD_CaveRoadBuilder)}");
            return base.BuildZone(Z);
        }
    }
}
