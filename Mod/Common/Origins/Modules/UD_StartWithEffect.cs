using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using XRL.CharacterBuilds.Qud;
using XRL.CharacterCreation;
using XRL.Collections;
using XRL.Language;
using XRL.Serialization.Parsers;
using XRL.World;
using XRL.World.Capabilities;

namespace XRL.Modules.Origins
{
    public class UD_StartWithEffect : OriginModule
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        public string Effect;

        public int DefaultDescriptionPriority = 1000;

        private readonly StringMap<int> _Description = new()
        {
            { "You start with the =effect.name= effect.", 300 }
        };
        protected string Description
        {
            set
            {
                _Description.Clear();
                if (value.IsNullOrEmpty())
                    return;

                if (value.Split('\n') is string[] entries)
                {
                    foreach (var entry in entries)
                    {
                        if (entry.Split(";;") is string[] parts
                            && parts.Length == 2
                            && parts[0] is string line
                            && int.TryParse(parts[1], out int priority))
                            _Description[line] = priority;
                        else
                            _Description[entry] = DefaultDescriptionPriority;
                    }
                }
                else
                {
                    if (value.Split(";;") is string[] parts
                            && parts.Length == 2
                            && parts[0] is string line
                            && int.TryParse(parts[1], out int priority))
                        _Description[line] = priority;
                    else
                        _Description[value] = DefaultDescriptionPriority;
                }
                return;
            }
        }

        private Effect _EffectInstance;
        public Effect EffectInstance => _EffectInstance ??= GetEffect(Effect, Tier);

        public bool PlayerOwnsEffect;

        public int Tier;

        private readonly StringMap<string> _Pass = new();
        public string Pass
        {
            set
            {
                if (value.IsNullOrEmpty())
                {
                    _Pass.Clear();
                    return;
                }

                if (value.Split('\n') is string[] entries)
                {
                    foreach (var entry in entries)
                    {
                        if (entry.Split(";;") is string[] parts
                            && parts.Length == 2)
                        {
                            _Pass[parts[0]] = parts[1];
                        }
                    }
                }
                else
                {
                    if (value.Split(";;") is string[] parts
                        && parts.Length == 2)
                        _Pass[parts[0]] = parts[1];
                }
                return;
            }
        }

        public override bool IsValid
            => base.IsValid
            && EffectInstance != null
            ;

        private static bool TrySetFieldToParsedValue(
            Effect FX,
            FieldInfo Field,
            string Value
            )
        {
            var fXType = FX.GetType();
            if (!IValueParser.TryGetParser(Field.FieldType, out IValueParser parser))
            {
                ThisMod.Warn($"{nameof(UD_StartWithEffect)} - No {nameof(IValueParser)} exists for {Field.FieldType} {fXType}.{Field.Name}");
                return false;
            }

            try
            {
                Field.SetValue(FX, parser.Parse(Value));
                return true;
            }
            catch (Exception x)
            {
                ThisMod.Error($"{nameof(UD_StartWithEffect)} - Failed to set {fXType}.{Field.Name} to '{Value}' as {Field.FieldType}: {x}");
            }
            return false;
        }

        public static bool TryGetEffect(
            string Name,
            int Tier,
            out Effect Effect
            )
        {
            Effect = null;
            if (Name.IsNullOrEmpty())
                return false;

            if (ModManager.ResolveType("XRL.World.Effects", Name) is not Type effectType)
                return false;

            if (Activator.CreateInstance(effectType) is not Effect effect)
                return false;

            if (effect.GetType().GetMethod(nameof(ITierInitialized.Initialize), new Type[] { typeof(int) }) is MethodInfo initializeMethod
                && initializeMethod.GetParameters() is ParameterInfo[] parameters
                && parameters.Length == 1
                && parameters[0].ParameterType == typeof(int))
                initializeMethod.Invoke(effect, new object[] { World.Capabilities.Tier.Constrain(Tier) });
            else
            if (effect is ITierInitialized tierInitializedEffect)
                tierInitializedEffect.Initialize(World.Capabilities.Tier.Constrain(Tier));

            Effect = effect;
            return true;
        }

        public static Effect GetEffect(string Name, int Tier)
            => TryGetEffect(Name, Tier, out var effect)
            ? effect
            : null
            ;

        public void TryPassArgsToEffect(Effect EffectInstance)
        {
            if (EffectInstance == null)
                return;

            var effectType = EffectInstance.GetType();
            Log($"{nameof(TryPassArgsToEffect)}, {nameof(Effect)}: {Effect}, {nameof(Pass)}: {_Pass.Count}");
            foreach (var entry in _Pass)
            {
                string fieldName = entry.Key;
                Log($"{nameof(fieldName)}: {fieldName}, value: {entry.Value}", Indent: 1);
                if (effectType.GetField(fieldName) is not FieldInfo field)
                {
                    ThisMod.Warn($"{effectType} does not have field {fieldName}");
                    continue;
                }

                if (entry.Value.Split('.') is not string[] chain)
                {
                    TrySetFieldToParsedValue(EffectInstance, field, entry.Value);
                    MetricsManager.LogModInfo(ThisMod, $"{nameof(UD_StartWithEffect)} - Set {effectType}.{field.Name} to '{entry.Value}' as {field.FieldType}");
                    continue;
                }
                using var chainRack = PooledRack<string>.Get(chain.Length);
                chainRack.AddRange(chain);

                bool getModule = false;
                object state = chainRack.ElementAt(0).EqualsNoCase("this")
                    ? this
                    : null
                    ;

                if (state != null)
                    chainRack.RemoveAt(0);

                Log($"Parsing value...", Indent: 2);
                while (!chainRack.IsNullOrEmpty()
                    && chainRack.TakeAt(0) is string link)
                {
                    string stateName = state?.GetType()?.ToString();
                    Log($"{nameof(link)}: {link}{(stateName.IsNullOrEmpty() ? null : $" ({stateName})")}", Indent: 3);
                    if (getModule == true)
                    {
                        if (state is not OriginModule stateModule
                            || state == this)
                        {
                            stateModule = Embark.GetOriginModules().FirstOrDefault(om => om.GetType().Name.EqualsNoCase(link));
                            if (stateModule != null)
                            {
                                state = stateModule;
                                getModule = false;
                                Log($"{nameof(stateModule)}", Indent: 4);
                                continue;
                            }
                            else
                            {
                                ThisMod.Warn($"{nameof(UD_StartWithEffect)} - No module '{link}' exists");
                                break;
                            }
                        }
                    }

                    if (link.EqualsNoCase("Module"))
                    {
                        getModule = true;
                        continue;
                    }

                    if (state != null)
                    {
                        try
                        {
                            if (state.GetType().GetField(link) is FieldInfo stateField)
                            {
                                state = stateField.GetValue(state);
                                Log($"{nameof(stateField)}", Indent: 4);
                            }
                            else
                            if (state.GetType().GetProperty(link) is PropertyInfo stateProp)
                            {
                                state = stateProp.GetValue(state);
                                Log($"{nameof(stateField)}", Indent: 4);
                            }
                            else
                            if (link.EndsWith("()")
                                && state.GetType().GetMethod(link[..^2], BindingFlags.Public | BindingFlags.Instance, null, new Type[0], new ParameterModifier[0]) is MethodInfo stateMethod
                                && stateMethod.ReturnType != typeof(void))
                            {
                                state = stateMethod.Invoke(state, new object[0]);
                                Log($"{nameof(stateField)}", Indent: 4);
                            }
                            else
                            {
                                state = null;
                                Log($"{nameof(state)} null", Indent: 4);
                            }

                            getModule = false;
                        }
                        catch (Exception x)
                        {
                            ThisMod.Error($"{nameof(UD_StartWithEffect)} - Failed getting value of field, property, or method '{link}' for {stateName}: {x}");
                            break;
                        }
                        if (state == null)
                        {
                            ThisMod.Warn($"{nameof(UD_StartWithEffect)} - {stateName} has no field, property, or method '{link}'");
                            break;
                        }
                        if (chainRack.IsNullOrEmpty())
                        {
                            try
                            {
                                field.SetValue(EffectInstance, state);
                                MetricsManager.LogModInfo(ThisMod, $"{nameof(UD_StartWithEffect)} - Set {effectType}.{field.Name} to '{link}' as {field.FieldType}");
                            }
                            catch (Exception x)
                            {
                                ThisMod.Error($"{nameof(UD_StartWithEffect)} - Failed to set field {effectType}.{field.Name} to '{link}' as {field.FieldType}: {x}");
                            }
                            break;
                        }
                    }

                    if (chainRack.IsNullOrEmpty())
                    {
                        if (TrySetFieldToParsedValue(EffectInstance, field, link))
                            MetricsManager.LogModInfo(ThisMod, $"{nameof(UD_StartWithEffect)} - Set {effectType}.{field.Name} to '{link}' as {field.FieldType}");

                        break;
                    }
                }
            }
        }

        public override bool ModifyDescription(Rack<SortedLine> Description)
        {
            if (EffectInstance != null
                && !_Description.IsNullOrEmpty())
            {
                foreach ((var line, var priority) in _Description)
                {
                    Description.Add(new SortedLine(
                        Text: Strings._T($"{nameof(UD_StartWithEffect)} Origin {line}", line)
                            .SetArgument("effect", EffectInstance)
                            .SetArgument("tier", World.Capabilities.Tier.Constrain(Tier))
                            .ToString(),
                        Priority: priority));
                }
            }
            return base.ModifyDescription(Description);
        }

        public Effect ApplyEffect(GameObject Object)
        {
            var originalEffect = EffectInstance;
            _EffectInstance = null;
            TryPassArgsToEffect(EffectInstance);

            if (EffectInstance == null)
                ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to instantiate effect: {Effect}");
            else
            if (!Object.ForceApplyEffect(EffectInstance, PlayerOwnsEffect ? Object : null))
                ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to force apply effect: {EffectInstance.DisplayName.Strip()}");

            var appliedEffect = EffectInstance;

            _EffectInstance = originalEffect;

            return appliedEffect;
        }

        public override bool HandleActiveEvent(EmbarkEvent E)
        {
            if (E.EventID == QudGameBootModule.BOOTEVENT_AFTERBOOTPLAYEROBJECT
                && E.Element is GameObject player
                && !Effect.IsNullOrEmpty()
                && !player.HasEffect(Effect))
            {
                ApplyEffect(player);
            }
            return base.HandleActiveEvent(E);
        }

        public override void RegisterActive(IEventRegistrar Registrar)
        {
            base.RegisterActive(Registrar);
            Registrar.Register(AfterZoneBuiltEvent.ID, EventOrder.EXTREMELY_EARLY);
        }

        public override bool HandleEvent(AfterZoneBuiltEvent E)
        {
            if (!Effect.IsNullOrEmpty()
                && The.Player?.HasEffect(Effect) is false)
            {
                if (EffectInstance == null)
                    ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to instantiate effect: {Effect}");
                else
                if (!The.Player.ForceApplyEffect(EffectInstance, PlayerOwnsEffect ? The.Player : null))
                    ThisMod.Warn($"{nameof(UD_StartWithEffect)} failed to force apply effect: {EffectInstance.DisplayName.Strip()}");
            }
            return base.HandleEvent(E);
        }

        private static bool DoLogging = false;
        private static void Log(string Message, int Indent = 0)
        {
            if (!DoLogging)
                return;

            string indent = "";
            for (int i = 0; i < Indent * 2; i++)
                indent += " ";
            UnityEngine.Debug.Log($"{indent}{Message}"); ;
        }
    }
}
