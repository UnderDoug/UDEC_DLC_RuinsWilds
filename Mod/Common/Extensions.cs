using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Genkit;

using XRL;
using XRL.Collections;
using XRL.World.WorldBuilders;

namespace UDEC_DLC_RuinsWilds.Mod
{
    public static class Extensions
    {
        public static IEnumerable<T> IteratorSafe<T>(this IEnumerable<T> Source)
            => Source
            ?? Enumerable.Empty<T>()
            ;

        public static bool Encapsulates(this XRL.Range Range, int Value)
            => Range != null
            && Range.Min <= Value
            && Range.Max >= Value
            ;

        public static IEnumerable<KeyValuePair<string, Location2D>> YieldBlocks(
            this JoppaWorldBuilder Builder,
            Predicate<string> RegionFilter = null,
            Box Box = null,
            bool Mutable = true,
            bool Shuffle = true
            )
        {
            if (Builder?.worldInfo?.terrainLocations is not Dictionary<string, List<Location2D>> terrainLocations)
                yield break;

            using var regions = ScopeDisposedList<string>.GetFromPoolFilledWith(terrainLocations.Keys);
            if (Shuffle)
                regions.ShuffleInPlace();

            foreach (var region in regions)
            {
                if (RegionFilter?.Invoke(region) is false)
                    continue;

                using var locations = ScopeDisposedList<Location2D>.GetFromPoolFilledWith(terrainLocations[region]);
                if (Shuffle)
                    locations.ShuffleInPlace();

                foreach (var location in locations)
                {
                    if (Box?.contains(location) is false)
                        continue;

                    if (Mutable
                        && !Builder.mutableMap.GetWorldBlockMutable(location))
                        continue;

                    yield return new(region, location);
                }
            }
        }

        public static Location2D ToWorldLocation(
            this Location2D Location,
            int ZoneX = 1,
            int ZoneY = 1
            )
            => Location2D.Get(
                X: ((Location?.X ?? 0) * 3) + ZoneX,
                Y: ((Location?.Y ?? 0) * 3) + ZoneY)
            ;

        public static T GetHighestAtOrBelowThreshold<T>(
            this IDictionary<int, T> Dictionary,
            int Threshold,
            T Default = default
            )
        {
            if (Dictionary.IsNullOrEmpty())
                return Default;

            using var keys = ScopeDisposedList<int>.GetFromPoolFilledWith(Dictionary.Keys.Where(i => Threshold >= i));
            if (keys.IsNullOrEmpty())
                return Default;

            keys.StableSortInPlace((x, y) => x.CompareTo(y));

            return Dictionary[keys.TakeAt(0)];
        }

        public static T GetLowestAtOrAboveThreshold<T>(
            this IDictionary<int, T> Dictionary,
            int Threshold,
            T Default = default
            )
        {
            if (Dictionary.IsNullOrEmpty())
                return Default;

            using var keys = ScopeDisposedList<int>.GetFromPoolFilledWith(Dictionary.Keys.Where(i => Threshold <= i));
            if (keys.IsNullOrEmpty())
                return Default;

            keys.StableSortInPlace((x, y) => -x.CompareTo(y));

            return Dictionary[keys.TakeAt(0)];
        }
    }
}
