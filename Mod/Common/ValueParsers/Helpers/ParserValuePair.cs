using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using XRL;
using XRL.Serialization.Parsers;

using static UDEC_DLC_RuinsWilds.Mod.Aggregators;

namespace UDEC_DLC_RuinsWilds.Mod.ValueParsers
{
    public class ValueParserPair<TKey, TValue> : IEquatable<ValueParserPair<TKey, TValue>>
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(ValueParserPair<TKey, TValue>).Assembly);

        private static Action<object> _Error;
        private static Action<object> Error
        {
            get
            {
                if (_Error == null)
                {
                    _Error = ThisMod.Error;
                    if (ModManager.GetMod(typeof(TKey).Assembly) is ModInfo tKeyMod)
                        _Error = tKeyMod.Error;
                    if (ModManager.GetMod(typeof(TValue).Assembly) is ModInfo tValueMod)
                        _Error = tValueMod.Error;
                }
                return _Error;
            }
        }

        public TKey Key;
        public TValue Value;

        public ValueParserPair()
            : base()
        { }

        public ValueParserPair(TKey Key, TValue Value)
            : this()
        {
            this.Key = Key;
            this.Value = Value;
        }

        public override bool Equals(object Obj)
        {
            if (Obj is ValueParserPair<TKey, TValue> parserPairObj)
                return Equals(parserPairObj);

            if (Obj is KeyValuePair<TKey, TValue> kvpObj)
                return KeyEquals(kvpObj.Key)
                    && ValueEquals(kvpObj.Value)
                    ;

            return base.Equals(Obj);
        }

        public override int GetHashCode()
            => (Key?.GetHashCode() ?? 0)
            ^ (Value?.GetHashCode() ?? 0)
            ;

        private bool KeyEquals(TKey OtherKey)
            => (Key is null
                || OtherKey is null)
            ? (Key is null) == (OtherKey is null)
            : Key.Equals(OtherKey)
            ;

        private bool ValueEquals(TValue OtherValue)
            => (Value is null
                || OtherValue is null)
            ? (Value is null) == (OtherValue is null)
            : Value.Equals(OtherValue)
            ;

        public bool Equals(ValueParserPair<TKey, TValue> Other)
            => Other != null
            && KeyEquals(Other.Key)
            && ValueEquals(Other.Value)
            ;

        public static implicit operator KeyValuePair<TKey, TValue>(ValueParserPair<TKey, TValue> ValueParserPair)
            => ValueParserPair != null
            ? new(ValueParserPair.Key, ValueParserPair.Value)
            : default
            ;

        public static implicit operator ValueParserPair<TKey, TValue>(KeyValuePair<TKey, TValue> KeyValuePair)
            => !Equals(KeyValuePair, default)
            ? new ValueParserPair<TKey, TValue>
                {
                    Key = KeyValuePair.Key,
                    Value = KeyValuePair.Value,
                }
            : default
            ;
    }
}
