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
    public class IntKeyedDictionaryParser<T> : IValueParser<Dictionary<int, T>>, IValueParser
    {
        protected static Dictionary<Type, string> LastDictionaryExpansionRequest = new(32);
        protected static Dictionary<Type, Dictionary<int, T>> LastDictionaryExpansionResult = new(32);
        protected static Dictionary<Type, Dictionary<string, Dictionary<int, T>>> CachedDictionaryExpansionsByType = new(32);

        private static ModInfo ThisMod => ModManager.GetMod(typeof(IntKeyedDictionaryParser<T>).Assembly);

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

        public Dictionary<int, T> Parse(string Value)
        {
            if (Value == null)
                return default;

            var output = new Dictionary<int, T>();            
            foreach ((var key, var rawValue) in CachedIntKeyedDictionaryExpansion(Value).IteratorSafe())
                output[key] = rawValue;

            return output;
        }

        public Dictionary<int, T> Parse(ReadOnlySpan<char> Value)
            => Parse(Value.ToString())
            ;

        public string Compose(Dictionary<int, T> Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<int, T>> parserPairParser))
            {
                Error?.Invoke($"{nameof(IntKeyedDictionaryParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {typeof(ValueParserPair<int, T>)}");
                return null;
            }

            return Value
                .Aggregate(
                    seed: (string)null,
                    func: (a, n) => parserPairParser.Compose(n) is string entry ? DoubleSemicolonDelimitedAggregator(a, entry) : a)
                ;
        }

        public static Dictionary<int, T> CachedIntKeyedDictionaryExpansion(string String)
        {
            if (String != null
                && String == LastDictionaryExpansionRequest.GetValue(typeof(T)))
                return LastDictionaryExpansionResult.GetValue(typeof(T));

            if (!CachedDictionaryExpansionsByType.TryGetValue(typeof(T), out var cachedDictionaryExpansions))
            {
                CachedDictionaryExpansionsByType[typeof(T)] = new();
                cachedDictionaryExpansions = CachedDictionaryExpansionsByType[typeof(T)];
            }

            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<int, T>> parserPairParser))
            {
                Error?.Invoke($"{nameof(IntKeyedDictionaryParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {typeof(ValueParserPair<int, T>)}");
                return default;
            }

            if (!cachedDictionaryExpansions.TryGetValue(String, out var cachedDictionaryExpansion))
            {
                var entries = String.Split(";;", StringSplitOptions.RemoveEmptyEntries);
                var dictionary = new Dictionary<int, T>(entries.Length);
                foreach (string entry in entries)
                {
                    if (parserPairParser.Parse(entry) is not ValueParserPair<int, T> pair)
                        Error?.Invoke($"Bad dictionary expansion part '{entry}'");
                    else
                    if (dictionary.ContainsKey(pair.Key))
                        Error?.Invoke($"Duplicate dictionary expansion entry '{pair.Key}'");
                    else
                        dictionary.Add(pair.Key, pair.Value);
                }

                cachedDictionaryExpansion = dictionary;
                cachedDictionaryExpansions.Add(String, cachedDictionaryExpansion);
            }

            LastDictionaryExpansionRequest[typeof(T)] = String;
            LastDictionaryExpansionResult[typeof(T)] = cachedDictionaryExpansion;
            return cachedDictionaryExpansion;
        }
    }

    [HasModSensitiveStaticCache]
    public class IntKeyedStringDictionaryParser : IntKeyedDictionaryParser<string>, IValueParser
    {
        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(new IntKeyedStringDictionaryParser());
        }
    }

    [HasModSensitiveStaticCache]
    public class IntKeyedIntDictionaryParser : IntKeyedDictionaryParser<int>, IValueParser
    {
        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(new IntKeyedIntDictionaryParser());
        }
    }
}
