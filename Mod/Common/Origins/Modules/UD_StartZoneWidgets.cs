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
    public class UD_StartZoneWidgets : OriginModule
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        public GlobalLocation StartLocation => Embark?.StartLocation;

        public int DefaultDescriptionPriority = 1000;

        private readonly StringMap<int> _Description = new();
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

        private readonly HashSet<string> _Widgets = new();
        public string Widgets
        {
            set
            {
                _Widgets.Clear();
                if (value.IsNullOrEmpty())
                    return;

                Log($"{nameof(UD_StartZoneWidgets)} Collecting Widgets");
                if (value.Split('\n') is string[] widgets)
                {
                    foreach (var widget in widgets)
                        if (GameObjectFactory.Factory.GetBlueprintIfExists(widget) is GameObjectBlueprint bp
                            && bp.InheritsFrom("Widget"))
                            if (_Widgets.Add(widget))
                                Log(widget, 1);
                }
                else
                {
                    if (GameObjectFactory.Factory.GetBlueprintIfExists(value) is GameObjectBlueprint bp
                        && bp.InheritsFrom("Widget"))
                        if (_Widgets.Add(value))
                            Log(value, 1);
                }
                return;
            }
        }

        public override bool ModifyDescription(Rack<SortedLine> Description)
        {
            if (!_Widgets.IsNullOrEmpty()
                && !_Description.IsNullOrEmpty())
            {
                foreach ((var line, var priority) in _Description)
                    Description.Add(new SortedLine(line, priority));
            }
            return base.ModifyDescription(Description);
        }

        public override void RegisterActive(IEventRegistrar Registrar)
        {
            base.RegisterActive(Registrar);
            Registrar.Register(ZoneBuiltEvent.ID, EventOrder.VERY_LATE);
        }

        public override bool HandleEvent(ZoneBuiltEvent E)
        {
            if (StartLocation != null
                && E.Zone.ZoneID == StartLocation.ZoneID)
            {
                Log($"{nameof(UD_StartZoneWidgets)}.{nameof(HandleEvent)}({nameof(ZoneBuiltEvent)}, {nameof(E)}.{nameof(E.Zone)}: {E.Zone.ZoneID}, {nameof(StartLocation)}: {StartLocation?.ZoneID ?? "null"}, {nameof(Widgets)}: {_Widgets.Count})");
                var cell = E.Zone.GetCell(0, 0);
                Log($"{nameof(UD_StartZoneWidgets)} Placing Widgets...");
                foreach (var widget in _Widgets)
                {
                    if (GameObject.Create(widget) is GameObject widgetObject)
                        Log(cell.AddObject(widgetObject, System: true)?.DebugName ?? $"MISSING_WIDGET ({widget})", 1);
                    else
                        Log($"Failed Creating {widget}", 1);
                }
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
