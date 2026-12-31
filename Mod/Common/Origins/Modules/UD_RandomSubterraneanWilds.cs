using System.Collections.Generic;

using Genkit;

using HistoryKit;

using Qud.API;

using XRL;
using XRL.Annals;
using XRL.Collections;
using XRL.World;
using XRL.World.Text;
using XRL.World.WorldBuilders;

using UDEC_DLC_RuinsWilds.Mod.Origins.Modules.Helpers;
using UDEC_DLC_RuinsWilds.Mod;
using System.Linq;

namespace XRL.Modules.Origins
{
    public class UD_RandomSubterraneanWilds : OriginModule
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        public string Region;
        public string VillageRegion;
        public Range RangeX;
        public Range RangeY;
        public Range RangeZ = new(11);
        public Range Distance;
        public HistoricEntity Village;
        public GeneratedLocationInfo Info;
        public Location3D Start;

        public override void Initialize()
        {
            base.Initialize();

            // if (Region.IsNullOrEmpty())
                // Region = Origin.Region?.Name;

            if (VillageRegion.IsNullOrEmpty())
                VillageRegion = Origin.Region?.Name;
        }

        public override void RegisterActive(IEventRegistrar Registrar)
        {
            Registrar.Register(InitializeHistoryEvent.ID);
            Registrar.Register(BeforeGenerateVillageEvent.ID);
            Registrar.Register(AfterGenerateVillageEvent.ID);
        }

        public override bool HandleEvent(InitializeHistoryEvent E)
        {
            if (!VillageRegion.IsNullOrEmpty())
            {
                Village = QudHistoryFactory.GenerateNewVillage(
                    History: E.History,
                    Year: HistoryAPI.GetFlipYear(),
                    Region: VillageRegion,
                    BaseFaction: null,
                    YearOffsetLow: 400,
                    YearOffsetHigh: 900,
                    EventAmount: 2,
                    VillageZero: true);
                The.Game.SetStringGameState("villageZeroName", Village.Name);
                The.Game.SetStringGameState("villageZeroRegion", VillageRegion);
                The.Game.SetBooleanGameState("VillageZeroHidden", Value: true);
            }
            return base.HandleEvent(E);
        }

        public override bool HandleEvent(BeforeGenerateVillageEvent E)
        {
            if (E.Village == Village
                && !Region.IsNullOrEmpty()
                && E.Builder is JoppaWorldBuilder joppaWorldBuilder)
            {
                if (TryFindLocations(
                    Builder: joppaWorldBuilder,
                    VillageLocation: out E.Location,
                    StartLocation: out Start))
                {
                    joppaWorldBuilder.mutableMap.SetWorldBlockMutable(E.Location, 0);
                    return true;
                }

                using var tB = TextBuilder.Get()
                    .Append(Origin.Name).Append('.').Append(nameof(UD_RandomSubterraneanWilds))
                    .Append(": Unable to find start location;")
                    .AppendLine().Append("\t").Append("Region: ").Append(Region ?? "None")
                    .AppendLine().Append("\t").Append("VillageRegion: ").Append(VillageRegion ?? "None")
                    .AppendLine().Append("\t").Append("RangeX: ").Append(RangeX?.ToString() ?? "None")
                    .AppendLine().Append("\t").Append("RangeY: ").Append(RangeY?.ToString() ?? "None")
                    .AppendLine().Append("\t").Append("RangeZ: ").Append(RangeZ?.ToString() ?? "None")
                    .AppendLine().Append("\t").Append("Distance: ").Append(Distance?.ToString() ?? "None");

                ThisMod.Error(tB.ToString());

                if (TryFindLocations(
                    Builder: joppaWorldBuilder,
                    VillageLocation: out E.Location,
                    StartLocation: out Start,
                    Constrain: false))
                {
                    joppaWorldBuilder.mutableMap.SetWorldBlockMutable(E.Location, 0);
                    return true;
                }
                tB.Rebase(Origin.Name).Append('.').Append(nameof(UD_RandomSubterraneanWilds))
                    .Append(": Second pass failed");
                ThisMod.Error(tB.ToString());
            }
            return base.HandleEvent(E);
        }

        public bool TryFindLocations(
            JoppaWorldBuilder Builder,
            out Location2D VillageLocation,
            out Location3D StartLocation,
            bool Constrain = true
            )
        {
            VillageLocation = null;
            StartLocation = null;
            var mutableMap = Builder.mutableMap;
            var terrainTypes = Builder.terrainTypes;
            var startLocations = new Rack<Location3D>();
            int radius = (Constrain && Distance != null) ? Distance.Max : 80;
            var possibleVillageLocations = !VillageRegion.IsNullOrEmpty()
                ? Builder.YieldBlocksWithin(VillageRegion)
                : Builder.YieldBlocks()
                ;
            foreach (var possibleVillageLocation in possibleVillageLocations)
            {
                if (Constrain)
                {
                    if (RangeX != null
                        && !RangeX.Encapsulates(possibleVillageLocation.X))
                        continue;

                    if (RangeY != null
                        && !RangeY.Encapsulates(possibleVillageLocation.Y))
                        continue;
                }

                startLocations.Clear();

                foreach (var regionLocation in possibleVillageLocation.YieldAdjacent(radius))
                {
                    if (possibleVillageLocation == regionLocation)
                        continue;

                    if (Constrain
                        && Distance != null
                        && !Distance.Encapsulates(possibleVillageLocation.Distance(regionLocation)))
                        continue;

                    if (!Region.IsNullOrEmpty())
                    {
                        if (!terrainTypes.TryGetValue(regionLocation, out var terrainRegion)
                            || terrainRegion != Region)
                            continue;
                    }

                    for (int i = RangeZ.Min; i < RangeZ.Max + 1; i++)
                    {
                        if (i == 10
                            && !mutableMap.GetWorldBlockMutable(regionLocation))
                            continue;

                        startLocations.Add(new Location3D(regionLocation, i));
                    }
                }
                if (!startLocations.IsNullOrEmpty())
                {
                    VillageLocation = possibleVillageLocation;
                    StartLocation = startLocations.GetRandomElement();
                    return true;
                }
            }
            return false;
        }

        public override bool HandleEvent(AfterGenerateVillageEvent E)
        {
            if (E.Village == Village)
                Info = E.Info;

            return base.HandleEvent(E);
        }

        public override bool ModifyLocation(GlobalLocation Location)
        {
            if (Start != null
                && Info != null)
            {
                Location.World = ZoneID.GetWorldID(Info.targetZone);
                Location.ParasangX = Start.X;
                Location.ParasangY = Start.Y;
                Location.ZoneZ = Start.Z;
                return false;
            }

            string startString = Start != null
                ? $"[{Start}]"
                : "null"
                ;
            string targetZone = Info?.targetZone ?? "null";
            ThisMod.Error($"{nameof(UD_RandomSubterraneanWilds)} start wasn't found! Start: {startString}, Info: {targetZone}");
            return true;
        }

        public override bool ModifyOpening(TextBuilder Opening, ReplaceBuilder Replace)
        {
            if (Village != null)
                Replace.AddArgument("village", Village.Name);

            return base.ModifyOpening(Opening, Replace);
        }
    }
}
