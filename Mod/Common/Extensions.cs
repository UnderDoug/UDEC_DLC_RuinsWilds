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

        public static IEnumerable<Location2D> YieldBlocks(
            this JoppaWorldBuilder Builder,
            Box Box = null,
            bool Mutable = true,
            bool Shuffle = true
            )
        {
            foreach ((var _, var locationList) in Builder.worldInfo.terrainLocations)
            {
                using var locations = ScopeDisposedList<Location2D>.GetFromPoolFilledWith(locationList);
                if (Shuffle)
                    locations.ShuffleInPlace();

                foreach (var location in locations)
                {
                    if (Box?.contains(location) is false)
                        continue;

                    if (Mutable
                        && !Builder.mutableMap.GetWorldBlockMutable(location))
                        continue;

                    yield return location;
                }
            }
        }
    }
}
