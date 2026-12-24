using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using XRL;
using XRL.Serialization.Parsers;

using static UDEC_DLC_RuinsWilds.Mod.Aggregators;

namespace UDEC_DLC_RuinsWilds.Mod.Common.ValueParsers
{
    public class StringKeyedValuePairParser<T> : IValueParser<KeyValuePair<string, T>>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(StringKeyedValuePairParser<T>).Assembly);

        public KeyValuePair<string, T> Parse(string Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                ThisMod.Error($"{nameof(StringKeyedDictionaryParser<T>)} failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}");
                return new();
            }
            
            if (Value == null)
                return new();

            if (!Value.Contains("::"))
                return new(Value, default);

            var parts = Value.Split("::");
            if (parts.Length > 2)
                parts[1] = parts[1..].Aggregate((string)null, DoubleColonDelimitedAggregator);

            return new(parts[0], tParser.Parse(parts[1]));
        }

        public KeyValuePair<string, T> Parse(ReadOnlySpan<char> Value)
            => Parse(Value.ToString())
            ;

        public string Compose(KeyValuePair<string, T> Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                ThisMod.Error($"{nameof(StringKeyedDictionaryParser<T>)} failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}");
                return Value.Key;
            }

            if (tParser.Compose(Value.Value) is not string parsedValue)
            {
                Action<object> error = MetricsManager.LogError;
                if (ModManager.GetMod(tParser.GetType().Assembly) is ModInfo otherMod)
                    error = otherMod.Error;

                error.Invoke($"{tParser.GetType().Name} failed to compose {nameof(T)} {typeof(T)}: {Value.Value}");

                return Value.Key;
            }
            

            return $"{Value.Key}::{parsedValue}";
        }
    }
}
