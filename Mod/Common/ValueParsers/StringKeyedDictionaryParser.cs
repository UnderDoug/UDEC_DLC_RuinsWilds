using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using XRL;
using XRL.Collections;
using XRL.Serialization.Parsers;

using static UDEC_DLC_RuinsWilds.Mod.Aggregators;

namespace UDEC_DLC_RuinsWilds.Mod.Common.ValueParsers
{
    public class StringKeyedDictionaryParser<T> : IValueParser<IDictionary<string, T>>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(StringKeyedDictionaryParser<T>).Assembly);

        public IDictionary<string, T> Parse(string Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                ThisMod.Error($"{nameof(StringKeyedDictionaryParser<T>)} failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}.");
                return null;
            }

            if (Value == null)
                return null;

            var output = new Dictionary<string, T>();            
            foreach ((var key, var rawValue) in Value.CachedDictionaryExpansion().IteratorSafe())
                output[key] = tParser.Parse(rawValue);

            return output;
        }

        public IDictionary<string, T> Parse(ReadOnlySpan<char> Value)
            => Parse(Value.ToString())
            ;

        public string Compose(IDictionary<string, T> Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<KeyValuePair<string, T>> kvpTParser))
            {
                ThisMod.Error($"{nameof(StringKeyedDictionaryParser<T>)} failed to find {nameof(IValueParser)} for {typeof(KeyValuePair<string, T>)}.");
                return null;
            }

            return Value
                .Aggregate(
                    seed: (string)null,
                    func: (a, n) => kvpTParser.Compose(n) is string entry ? DoubleSemicolonDelimitedAggregator(a, entry) : a)
                ;
        }
    }

    [HasModSensitiveStaticCache]
    public class StringKeyedStringDictionaryParser : StringKeyedDictionaryParser<string>, IValueParser
    {
        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(new StringKeyedStringDictionaryParser());
        }
    }

    [HasModSensitiveStaticCache]
    public class StringKeyedIntDictionaryParser : StringKeyedDictionaryParser<int>, IValueParser
    {
        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(new StringKeyedIntDictionaryParser());
        }
    }

    public class StringMapParser<T> : IValueParser<StringMap<T>>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(StringKeyedDictionaryParser<T>).Assembly);

        public StringMap<T> Parse(string Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<IDictionary<string, T>> dictionaryParser))
            {
                ThisMod.Error($"{nameof(StringMapParser<T>)} failed to find {nameof(IValueParser)} for {typeof(IDictionary<string, T>)}.");
                return null;
            }

            if (dictionaryParser.Parse(Value) is not IDictionary<string, T> baseParsed)
                return null;

            var output = new StringMap<T>(baseParsed.Count);
            foreach ((var key, var value) in baseParsed)
                output[key] = value;

            return output;
        }

        public StringMap<T> Parse(ReadOnlySpan<char> Value)
            => Parse(Value.ToString())
            ;

        public string Compose(StringMap<T> Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<IDictionary<string, T>> dictionaryParser))
            {
                ThisMod.Error($"{nameof(StringMapParser<T>)} failed to find {nameof(IValueParser)} for {typeof(IDictionary<string, T>)}.");
                return null;
            }

            return dictionaryParser.Compose(Value);
        }
    }

    [HasModSensitiveStaticCache]
    public class StringStringMapParser : StringMapParser<string>, IValueParser
    {
        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(new StringStringMapParser());
        }
    }

    [HasModSensitiveStaticCache]
    public class IntStringMapParser : StringMapParser<int>, IValueParser
    {
        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(new IntStringMapParser());
        }
    }
}
