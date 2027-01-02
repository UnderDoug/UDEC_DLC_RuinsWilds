using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using XRL;
using XRL.Serialization.Parsers;

using static UDEC_DLC_RuinsWilds.Mod.Aggregators;

namespace UDEC_DLC_RuinsWilds.Mod.ValueParsers
{
    public class IntKeyedValuePairParser<T>
        : IValueParser<ValueParserPair<int, T>>
        , IValueParser<KeyValuePair<int, T>>
        , IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(IntKeyedValuePairParser<T>).Assembly);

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

        public ValueParserPair<int, T> Parse(string Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                Error?.Invoke($"{nameof(IntKeyedValuePairParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}");
                return default;
            }
            
            if (Value == null)
                return default;

            if (!IValueParser.TryGetParser(out IValueParser<int> intParser))
            {
                Error?.Invoke($"{nameof(IntKeyedValuePairParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {typeof(int)}");
                return default;
            }

            if (!Value.Contains("::"))
                return new(intParser.Parse(Value), default);

            var parts = Value.Split("::", 2);
            if (parts.Length > 2)
                parts[1] = parts[1].Aggregate((string)null, DoubleColonDelimitedAggregator);

            return new(intParser.Parse(parts[0]), tParser.Parse(parts[1]));
        }

        public ValueParserPair<int, T> Parse(ReadOnlySpan<char> Value)
            => Parse(Value.ToString())
            ;

        KeyValuePair<int, T> IValueParser<KeyValuePair<int, T>>.Parse(ReadOnlySpan<char> Value)
            => Parse(Value)
            ;

        public string Compose(ValueParserPair<int, T> Value)
        {
            if (!IValueParser.TryGetParser(out IValueParser<T> tParser))
            {
                Error?.Invoke($"{nameof(IntKeyedValuePairParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {nameof(T)} {typeof(T)}");
                return null;
            }

            if (!IValueParser.TryGetParser(out IValueParser<int> intParser))
            {
                Error?.Invoke($"{nameof(IntKeyedValuePairParser<T>)}<{typeof(T).Name}> failed to find {nameof(IValueParser)} for {typeof(int)}");
                return null;
            }

            if (tParser.Compose(Value.Value) is not string parsedValue)
            {
                Action<object> error = MetricsManager.LogError;
                if (ModManager.GetMod(tParser.GetType().Assembly) is ModInfo otherMod)
                    error = otherMod.Error;

                error.Invoke($"{tParser.GetType().Name} failed to compose {nameof(T)} {typeof(T)}: {Value.Value}");

                return intParser.Compose(Value.Key);
            }
            
            return $"{intParser.Compose(Value.Key)}::{parsedValue}";
        }

        object IValueParser.Parse(string Value)
            => Parse(Value)
            ;

        object IValueParser.Parse(ReadOnlySpan<char> Value)
            => Parse(Value)
            ;

        string IValueParser.Compose(object Value)
        {
            if (Value is ValueParserPair<int, T> parserValue)
                return Compose(parserValue);

            if (Value is KeyValuePair<int, T> kvpValue)
                return Compose(kvpValue);

            return Value?.ToString();
        }
    }

    [HasModSensitiveStaticCache]
    public class IntKeyedStringValuedPairParser : IntKeyedValuePairParser<string>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(IntKeyedStringValuedPairParser).Assembly);

        private static readonly IntKeyedStringValuedPairParser Instance = new();

        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(Instance as IValueParser<ValueParserPair<int, string>>);
            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<int, string>> _))
                ThisMod.Warn($"{nameof(IntKeyedStringValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(ValueParserPair<int, string>)}");
            IValueParser.Add(Instance as IValueParser<KeyValuePair<int, string>>);
            if (!IValueParser.TryGetParser(out IValueParser<KeyValuePair<int, string>> _))
                ThisMod.Warn($"{nameof(IntKeyedStringValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(KeyValuePair<int, string>)}");
        }
    }

    [HasModSensitiveStaticCache]
    public class IntKeyedIntValuedPairParser : IntKeyedValuePairParser<int>, IValueParser
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(IntKeyedIntValuedPairParser).Assembly);

        private static readonly IntKeyedIntValuedPairParser Instance = new();

        [ModSensitiveCacheInit]
        public static void AddThisParser()
        {
            IValueParser.Add(Instance as IValueParser<ValueParserPair<int, int>>);
            if (!IValueParser.TryGetParser(out IValueParser<ValueParserPair<int, int>> _))
                ThisMod.Warn($"{nameof(IntKeyedIntValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(ValueParserPair<int, int>)}");
            IValueParser.Add(Instance as IValueParser<KeyValuePair<int, int>>);
            if (!IValueParser.TryGetParser(out IValueParser<KeyValuePair<int, int>> _))
                ThisMod.Warn($"{nameof(IntKeyedIntValuedPairParser)} failed to {nameof(AddThisParser)} for {typeof(KeyValuePair<int, int>)}");
        }
    }
}
