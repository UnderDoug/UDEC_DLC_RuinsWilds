using System.Linq;
using System;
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
using XRL.Blueprints;
using XRL.World.Capabilities;

using UDEC_DLC_RuinsWilds.Mod.Origins.Modules.Helpers;
using UDEC_DLC_RuinsWilds.Mod;

namespace XRL.Modules.Origins
{
    public class UD_RandomSubterraneanWilds : RandomWilds
    {
        public const string PREFIX = "UDEC_";
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        public Range RangeZ = new(11);
        public Range RangeSurfaceTier;

        private Location3D _Start;
        public new Location3D Start
        {
            get => _Start;
            set
            {
                _Start = value;
                base.Start = Start;
            }
        }

        public override void Initialize()
        {
            RangeZ ??= new(11);
            RangeZ.Min = Math.Clamp(RangeZ.Min, 11, 49);
            RangeZ.Max = Math.Clamp(RangeZ.Max, 11, 49);

            if (RangeSurfaceTier != null)
            {
                RangeSurfaceTier.Min = Tier.Constrain(RangeSurfaceTier.Min);
                RangeSurfaceTier.Max = Tier.Constrain(RangeSurfaceTier.Max);
            }

            if (Region.IsNullOrEmpty())
            {
                Region = Origin.Region?.Name?.Replace(PREFIX, "");

                if (Region.IsNullOrEmpty())
                    Region = "Underground";

                if (Region?.Contains("Underground-") is false)
                    Region += $"-{GetRegionTier()}";
            }
            if (VillageRegion.IsNullOrEmpty())
            {
                VillageRegion = Region;
                if (VillageRegion?.Contains("Underground") is not true)
                    VillageRegion = "Underground";

                if (!VillageRegion.Contains("Underground-"))
                    VillageRegion += $"-{GetRegionTier()}";
            }
            base.Initialize();

            int GetRegionTier()
                => Origin.Region is not Region region
                ? Tier.Constrain(Average((int)Math.Floor((RangeZ.Min - 10) / 5f) + 1, (int)Math.Floor((RangeZ.Max - 10) / 5f) + 1))
                : Tier.Constrain(region.Tier)
                ;

            int Average(params int[] Numbers)
                => (Numbers?.Aggregate(0, (a, n) => a + n) ?? 0) / Math.Min(1, Numbers?.Count() ?? 1)
                ;
        }

        /*public override void RegisterActive(IEventRegistrar Registrar)
        {
            Registrar.Register(InitializeHistoryEvent.ID);
            Registrar.Register(BeforeGenerateVillageEvent.ID);
            Registrar.Register(AfterGenerateVillageEvent.ID);
        }*/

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
                Log($"{nameof(UD_RandomSubterraneanWilds)}.{nameof(InitializeHistoryEvent)} {nameof(Village)}.{nameof(Village.Name)}: {Village.Name}");
            }
            return true;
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
                    StartLocation: out _Start))
                {
                    base.Start = Start;
                    joppaWorldBuilder.mutableMap.SetWorldBlockMutable(E.Location, 0);
                    return true;
                }

                using var tB = TextBuilder.Get()
                    .Append(Origin.Name).Append('.').Append(nameof(UD_RandomSubterraneanWilds)).Append(": Unable to find start location;")
                    .AppendLine().Append("\t").Append(nameof(Region)).Append(": ").Append(Region ?? "None")
                    .AppendLine().Append("\t").Append(nameof(VillageRegion)).Append(": ").Append(VillageRegion ?? "None")
                    .AppendLine().Append("\t").Append(nameof(RangeX)).Append(": ").Append(RangeX?.ToString() ?? "None")
                    .AppendLine().Append("\t").Append(nameof(RangeY)).Append(": ").Append(RangeY?.ToString() ?? "None")
                    .AppendLine().Append("\t").Append(nameof(RangeZ)).Append(": ").Append(RangeZ?.ToString() ?? "None")
                    .AppendLine().Append("\t").Append(nameof(RangeSurfaceTier)).Append(": ").Append(RangeSurfaceTier?.ToString() ?? "None")
                    .AppendLine().Append("\t").Append(nameof(Distance)).Append(": ").Append(Distance?.ToString() ?? "None");

                ThisMod.Error(tB.ToString());

                if (TryFindLocations(
                    Builder: joppaWorldBuilder,
                    VillageLocation: out E.Location,
                    StartLocation: out _Start,
                    Constrain: false))
                {
                    base.Start = Start;
                    joppaWorldBuilder.mutableMap.SetWorldBlockMutable(E.Location, 0);
                    return true;
                }
                tB.Rebase(Origin.Name).Append('.').Append(nameof(UD_RandomSubterraneanWilds)).Append(": Second pass failed");

                ThisMod.Error(tB.ToString());
            }
            return true;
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

            string thisMethod = $"{nameof(UD_RandomSubterraneanWilds)}.{nameof(TryFindLocations)}";

            var mutableMap = Builder.mutableMap;
            var terrainTypes = Builder.terrainTypes;
            var startLocations = new Rack<Location3D>();

            int radius = (Constrain && Distance != null) ? Distance.Max : 80;
            var possibleVillageLocations = Builder.YieldBlocks(
                RegionFilter: delegate (string region)
                {
                    if (VillageRegion?.Contains("Underground") is false)
                        return region == VillageRegion;

                    if (VillageRegion?.Contains("@") is true
                        && !VillageRegion.EndsWith("@"))
                        return region == VillageRegion.Split("@")[^1];

                    return !Constrain
                        || !Blueprints.Region.TryGet(region, out Region regionBlueprint)
                        || RangeSurfaceTier?.Encapsulates(regionBlueprint.Tier) is not false
                        ;
                });

            Log($"{thisMethod}({nameof(Constrain)}: {Constrain}, {nameof(Region)}: {Region ?? "None"}, {nameof(VillageRegion)}: {VillageRegion ?? "None"}); {nameof(possibleVillageLocations)}: {possibleVillageLocations.Count()}");
            foreach ((var possibleVillageRegion, var possibleVillageLocation) in possibleVillageLocations)
            {
                var region = Blueprints.Region.Get(possibleVillageRegion);
                Log($"{nameof(possibleVillageRegion)}: {region?.Name ?? possibleVillageRegion} ({region?.DisplayName ?? "MISSING_DISPLAY_NAME"}) @ [{possibleVillageLocation}], {nameof(Tier)}: {(region?.Tier)?.ToString() ?? "NO_TIER"}", Indent: 1);

                if (Constrain
                    && RangeX?.Encapsulates(possibleVillageLocation.X) is false)
                    continue;

                if (Constrain
                    && RangeY?.Encapsulates(possibleVillageLocation.Y) is false)
                    continue;

                if (Constrain
                    && Blueprints.Region.TryGet(possibleVillageRegion, out Region regionBlueprint)
                    && RangeSurfaceTier?.Encapsulates(regionBlueprint.Tier) is false)
                    continue;

                startLocations.Clear();

                foreach (var regionLocation in possibleVillageLocation.YieldAdjacent(radius))
                {
                    if (possibleVillageLocation == regionLocation)
                        continue;

                    if (Constrain
                        && Distance?.Encapsulates(possibleVillageLocation.Distance(regionLocation)) is false)
                        continue;

                    if (regionLocation.X > 79
                        || regionLocation.Y > 24)
                        continue;

                    if (!Region.IsNullOrEmpty()
                        && Region.Contains("@")
                        && !Region.EndsWith("@"))
                    {
                        if (!terrainTypes.TryGetValue(regionLocation, out var terrainRegion)
                            || terrainRegion != Region.Split('@')[^1])
                            continue;
                    }

                    for (int i = RangeZ.Min; i < RangeZ.Max + 1; i++)
                    {
                        if (i == 10
                            && !mutableMap.GetWorldBlockMutable(regionLocation))
                            continue;

                        var startingLocation = Location3D.Get(regionLocation, i);
                        Log($"{nameof(startLocations)}.Add: {startingLocation}", Indent: 2);
                        startLocations.Add(startingLocation);
                    }
                }
                if (!startLocations.IsNullOrEmpty())
                {
                    VillageLocation = possibleVillageLocation;
                    StartLocation = startLocations.GetRandomElement();
                    Log($"{thisMethod} {nameof(VillageLocation)}: {VillageLocation}, {nameof(StartLocation)}: {StartLocation}", Indent: 1);
                    return true;
                }
            }
            return false;
        }

        /*public override bool HandleEvent(AfterGenerateVillageEvent E)
        {
            if (E.Village == Village)
                Info = E.Info;

            return base.HandleEvent(E);
        }*/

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

        /*public override bool ModifyOpening(TextBuilder Opening, ReplaceBuilder Replace)
        {
            if (Village != null)
                Replace.AddArgument("village", Village.Name);

            return base.ModifyOpening(Opening, Replace);
        }*/

        private static bool DoLogging = true;
        private static void Log(string Message, int Indent = 0)
        {
            if (!DoLogging)
                return;

            string indent = "";
            for (int i = 0; i < Indent * 2; i++)
                indent += " ";
            UnityEngine.Debug.Log($"{indent}{Message}"); ;
        }
    }
}
