using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using XRL;
using XRL.Serialization.Parsers;

using static UDEC_DLC_RuinsWilds.Mod.Aggregators;

namespace UDEC_DLC_RuinsWilds.Mod.ValueParsers
{
    public class StringKeyedValuePairParser<T>
        : IValueParser<ValueParserPair<string, T>>
        , IValueParser<KeyValuePair<string, T>>
        , IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(StringKeyedValuePairParser<T>).Assembly);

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

        public ValueParserPair<string, T> Parse(string Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                Error?.Invoke($"{nameof(StringKeyedValuePairParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}");
                return new();
            }
            
            if (Value == null)
                return new();

            if (!Value.Contains("::"))
                return new(Value, default);

            var parts = Value.Split("::", 2);
            if (parts.Length > 2)
                parts[1] = parts[1].Aggregate((string)null, DoubleColonDelimitedAggregator);

            return new(parts[0], tParser.Parse(parts[1]));
        }

        public ValueParserPair<string, T> Parse(ReadOnlySpan<char> Value)
            => Parse(Value.ToString())
            ;

        KeyValuePair<string, T> IValueParser<KeyValuePair<string, T>>.Parse(ReadOnlySpan<char> Value)
            => Parse(Value)
            ;

        public string Compose(ValueParserPair<string, T> Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                Error?.Invoke($"{nameof(StringKeyedValuePairParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}");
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

        object IValueParser.Parse(string Value)
            => Parse(Value)
            ;

        object IValueParser.Parse(ReadOnlySpan<char> Value)
            => Parse(Value)
            ;

        string IValueParser.Compose(object Value)
        {
            if (Value is ValueParserPair<string, T> parserValue)
                return Compose(parserValue);

            if (Value is KeyValuePair<string, T> kvpValue)
                return Compose(kvpValue);

            return Value?.ToString();
        }
    }

    [HasModSensitiveStaticCache]
    public class StringKeyedStringValuedPairParser : StringKeyedValuePairParser<string>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(StringKeyedStringValuedPairParser).Assembly);

        private static readonly StringKeyedStringValuedPairParser Instance = new();

        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(Instance as IValueParser<ValueParserPair<string, string>>);
            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<string, string>> _))
                ThisMod.Warn($"{nameof(StringKeyedStringValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(ValueParserPair<string, string>)}");
            IValueParser.Add(Instance as IValueParser<KeyValuePair<string, string>>);
            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<string, string>> _))
                ThisMod.Warn($"{nameof(StringKeyedStringValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(ValueParserPair<string, string>)}");
        }
    }

    [HasModSensitiveStaticCache]
    public class StringKeyedIntValuedPairParser : StringKeyedValuePairParser<int>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(StringKeyedIntValuedPairParser).Assembly);

        private static readonly StringKeyedIntValuedPairParser Instance = new();

        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(Instance as IValueParser<ValueParserPair<string, int>>);
            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<string, int>> _))
                ThisMod.Warn($"{nameof(StringKeyedIntValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(ValueParserPair<string, int>)}");
            IValueParser.Add(Instance as IValueParser<KeyValuePair<string, int>>);
            if (!IValueParser.TryGetParser(out IValueParser<KeyValuePair<string, int>> _))
                ThisMod.Warn($"{nameof(StringKeyedIntValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(KeyValuePair<string, int>)}");
        }
    }
}
