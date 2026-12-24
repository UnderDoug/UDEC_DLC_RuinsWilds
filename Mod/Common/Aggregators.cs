using System;
using System.Collections.Generic;
using System.Text;

namespace UDEC_DLC_RuinsWilds.Mod
{
    public static class Aggregators
    {
        public static string DelimitedAggregator<T>(string Accumulator, T Next, string Delimiter)
            => Next is not null
            ? $"{Accumulator}{(!Accumulator.IsNullOrEmpty() ? Delimiter : null)}{Next}"
            : Accumulator
            ;

        public static string CommaDelimitedAggregator<T>(string Accumulator, T Next)
            => DelimitedAggregator(Accumulator, Next, ",")
            ;

        public static string CommaSpaceDelimitedAggregator<T>(string Accumulator, T Next)
            => DelimitedAggregator(Accumulator, Next, ", ")
            ;

        public static string NewlineDelimitedAggregator<T>(string Accumulator, T Next)
            => DelimitedAggregator(Accumulator, Next, "\n")
            ;

        public static string DoubleColonDelimitedAggregator<T>(string Accumulator, T Next)
            => DelimitedAggregator(Accumulator, Next, "::")
            ;

        public static string DoubleSemicolonDelimitedAggregator<T>(string Accumulator, T Next)
            => DelimitedAggregator(Accumulator, Next, ";;")
            ;
    }
}
