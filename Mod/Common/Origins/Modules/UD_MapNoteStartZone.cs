using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Qud.API;

using XRL.CharacterBuilds.Qud;
using XRL.CharacterCreation;
using XRL.Collections;
using XRL.Language;
using XRL.Serialization.Parsers;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Text.Attributes;
using XRL.World.Text.Delegates;

namespace XRL.Modules.Origins
{
    [HasVariableReplacer]
    public class UD_MapNoteStartZone : OriginModule
    {
        private static ModInfo ThisMod => ModManager.GetMod(typeof(UD_StartWithEffect).Assembly);

        public GlobalLocation StartLocation => Embark?.StartLocation;

        public string EntryText = "Starting Location";
        public string Category = "Miscellaneous";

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
                Log($"{nameof(UD_MapNoteStartZone)}.{nameof(HandleEvent)}({nameof(ZoneBuiltEvent)}, {nameof(E)}.{nameof(E.Zone)}: {E.Zone.ZoneID}, {nameof(StartLocation)}: {StartLocation?.ZoneID ?? "null"})");
                JournalAPI.AddMapNote(
                    ZoneID: StartLocation.ZoneID,
                    text: Strings._T($"{nameof(UD_MapNoteStartZone)} Origin MapNote {nameof(EntryText)}", EntryText)
                        .SetArgument("zone", E.Zone)
                        .SetArgument("WithTileColorShader", Argument: true)
                        .ToString(),
                    category: Category,
                    revealed: true,
                    sold: true);
            }
            return base.HandleEvent(E);
        }

        [VariableReplacer(new string[] { "terrainName" }, Capitalization = true)]
        public static void TerrainName(
            VariableContext Context,
            Zone Zone,
            bool WithTileColorShader = false
            )
        {
            if (Zone.GetTerrainObject() is GameObject zoneTerrain)
            {
                string shader = null;
                if (WithTileColorShader)
                {
                    string tileColor = zoneTerrain?.Render?.GetTileForegroundColor();
                    string detailColour = zoneTerrain?.Render?.DetailColor;
                    if (detailColour.IsNullOrEmpty())
                        detailColour = tileColor;

                    if (tileColor.IsNullOrEmpty()
                        || detailColour.IsNullOrEmpty())
                        shader = tileColor ?? detailColour;
                    else
                        shader = $"{tileColor}-{detailColour} alternation";
                }

                string zoneTerrainName = Strings._T("Zone - Terrain Name", "=zone.subterranean|color#subShader==terrain.name|strip|color#shader=")
                    .SetArgument("terrain", zoneTerrain)
                    .SetArgument("shader", shader)
                    .SetArgument("zone.subterranean", Zone.Z > 10 ? "subterranean " : "")
                    .SetArgument("subShader", Zone.Z > 10 ? "K" : "")
                    .ToString();

                Context.Value.Append(zoneTerrainName);

                if (Context.Capitalize)
                    Context.Value.InitUpper();

                Log($"{Context.Value}");
            }
        }

        private static bool DoLogging = true;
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
