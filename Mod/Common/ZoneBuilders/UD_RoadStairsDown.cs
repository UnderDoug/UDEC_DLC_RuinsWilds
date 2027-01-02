namespace XRL.World.ZoneBuilders
{
    public class UD_RoadStairsDown : IConnectionBuilder
    {
        public bool BuildZone(Zone Z)
        {
            bool added = false;
            foreach (var zoneConnection in The.ZoneManager.GetZoneConnectionsCopy(Z.ZoneID))
            {
                if (zoneConnection.Type != "StairsDown")
                    continue;

                var stairCell = Z.GetCell(zoneConnection.X, zoneConnection.Y);
                if (!stairCell.HasObjectWithTag("Stairs"))
                {
                    if (stairCell.IsReachable())
                        stairCell.Clear();

                    stairCell.ClearWalls();
                    stairCell.AddObject(zoneConnection.Object.IsNullOrEmpty() ? "StairsDown" : zoneConnection.Object);
                    added = true;
                }
            }
            if (The.ZoneManager.IsZoneBuilt(The.ZoneManager.GetZoneFromIDAndDirection(Z.ZoneID, "d")))
                return true;

            return true;
        }
    }
}
