using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using XRL;
using XRL.Collections;
using XRL.Serialization.Parsers;

using static UDEC_DLC_RuinsWilds.Mod.Aggregators;

namespace UDEC_DLC_RuinsWilds.Mod.ValueParsers
{
    public class StringKeyedDictionaryParser<T> : IValueParser<Dictionary<string, T>>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(StringKeyedDictionaryParser<T>).Assembly);

        private static Action<object> _Error;
        private static Action<object> Error
        {
            get
            {
                if (_Error == null)
                {
                    _Error = ThisMod.Error;
                    if (ModManager.GetMod(typeof(T).Assembly) is ModInfo otherMod)
                        _Error = otherMod.Error;
                }
                return _Error;
            }
        }

        public Dictionary<string, T> Parse(string Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                Error?.Invoke($"{nameof(StringKeyedDictionaryParser<T>)} failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}.");
                return null;
            }

            if (Value == null)
                return null;

            var output = new Dictionary<string, T>();            
            foreach ((var key, var rawValue) in Value.CachedDictionaryExpansion().IteratorSafe())
                output[key] = tParser.Parse(rawValue);

            return output;
        }

        public Dictionary<string, T> Parse(ReadOnlySpan<char> Value)
            => Parse(Value.ToString())
            ;

        public string Compose(Dictionary<string, T> Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<string, T>> parserPairParser))
            {
                Error?.Invoke($"{nameof(StringKeyedDictionaryParser<T>)} failed to find {nameof(IValueParser)} for {typeof(ValueParserPair<string, T>)}.");
                return null;
            }

            return Value
                .Aggregate(
                    seed: (string)null,
                    func: (a, n) => parserPairParser.Compose(n) is string entry ? DoubleSemicolonDelimitedAggregator(a, entry) : a)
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

        private static Action<object> _Error;
        private static Action<object> Error
        {
            get
            {
                if (_Error == null)
                {
                    _Error = ThisMod.Error;
                    if (ModManager.GetMod(typeof(T).Assembly) is ModInfo otherMod)
                        _Error = otherMod.Error;
                }
                return _Error;
            }
        }

        public StringMap<T> Parse(string Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<Dictionary<string, T>> dictionaryParser))
            {
                Error?.Invoke($"{nameof(StringMapParser<T>)} failed to find {nameof(IValueParser)} for {typeof(Dictionary<string, T>)}.");
                return null;
            }

            if (dictionaryParser.Parse(Value) is not Dictionary<string, T> baseParsed)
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
            if (!IValueParser.TryGetParser(out IValueParser<Dictionary<string, T>> dictionaryParser))
            {
                Error?.Invoke($"{nameof(StringMapParser<T>)} failed to find {nameof(IValueParser)} for {typeof(Dictionary<string, T>)}.");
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
