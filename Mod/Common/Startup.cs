using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

using HarmonyLib;

using XRL;
using XRL.Blueprints;
using XRL.Collections;

using static UDEC_DLC_RuinsWilds.Mod.Aggregators;

namespace UDEC_DLC_RuinsWilds.Mod
{
    [HasModSensitiveStaticCache]
    public static class Startup
    {
        [ModSensitiveCacheInit]
        public static void AdjustBlueprintLoaders()
        {
            ModuleBlueprint.Loader.ElementHandlers["[Default]"] = AlternateHandleDefaultNode;
            PartBlueprint.Loader.ElementHandlers["[Default]"] = AlternateHandleDefaultNode;
        }

        public static void AlternateHandleDefaultNode(ModuleBlueprint Basis, BlueprintReader Reader)
        {
            if (Reader.NodeType != System.Xml.XmlNodeType.Element
                || Reader.Name == "Name"
                || Reader.Name == "Load"
                || !Reader.TryGetAttribute("Key", out var key)
                || AccessTools.Field(typeof(ModuleBlueprint), "RawValues") is not FieldInfo rawValuesField)
            {
                ModuleBlueprint.Loader.HandleDefaultNode(Basis, Reader);
                return;
            }
            var rawValuesObject = rawValuesField.GetValue(Basis);

            if (rawValuesObject == null)
                rawValuesField.SetValue(Basis, new Dictionary<string, string>());

            if (rawValuesField.GetValue(Basis) is not Dictionary<string, string> rawValues
                || !Reader.TryParseSimpleNode<string>(out var value)
                || AccessTools.Field(typeof(ModuleBlueprint), "FinishDelegate") is not FieldInfo finishDelegateField)
            {
                ModuleBlueprint.Loader.HandleDefaultNode(Basis, Reader);
                return;
            }

            if (finishDelegateField.GetValue(Basis) == null)
            {
                var onFactoryFinishMethod = AccessTools.Method(typeof(ModuleBlueprint), nameof(Basis.OnFactoryFinish));
                finishDelegateField.SetValue(Basis, Delegate.CreateDelegate(typeof(Action<Factory>), Basis, onFactoryFinishMethod));
                Reader.Factory.OnFinish += finishDelegateField.GetValue(Basis) as Action<Factory>;
            }

            if (!rawValues.ContainsKey(Reader.Name))
                rawValues[Reader.Name] = $"{key}::{value}";
            else
            if (rawValues[Reader.Name] is string valuesString)
            {
                if (valuesString.Contains($"{key}::"))
                {
                    using var values = ScopeDisposedList<string>.GetFromPoolFilledWith(rawValues[Reader.Name].Split(";;"));
                    var existingEntry = values.FirstOrDefault(s => s.StartsWith($"{key}::"));
                    valuesString = values.Where(s => !s.StartsWith($"{key}::")).Aggregate((string)null, DoubleSemicolonDelimitedAggregator);
                }
                rawValues[Reader.Name] = DoubleSemicolonDelimitedAggregator(valuesString, $"{key}::{value}");
            }
        }
    }
}
