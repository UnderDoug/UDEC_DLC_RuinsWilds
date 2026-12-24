using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace UDEC_DLC_RuinsWilds.Mod
{
    public static class Extensions
    {

        public static IEnumerable<T> IteratorSafe<T>(this IEnumerable<T> Source)
            => Source
            ?? Enumerable.Empty<T>()
            ;
    }
}
