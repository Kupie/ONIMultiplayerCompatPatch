using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MultiplayerCompatPatch.Infrastructure;
using UnityEngine;

namespace MultiplayerCompatPatch.ResearchQueueCompat
{
    public static class ResearchQueueCompatPatches
    {
        private const string ResearchQueueType = "PeterHan.ResearchQueue.ResearchQueuePatches";
        private const string StateType = "ONI_Together.Networking.Packets.World.ResearchStatePacket";
        private static readonly FieldInfo QueueField = AccessTools.Field(typeof(Research), "queuedTech");
        private static readonly FieldInfo ScreenField = AccessTools.Field(typeof(ManagementMenu), "researchScreen");
        internal static readonly MethodInfo AddTech = AccessTools.Method(typeof(Research), "AddTechToQueue", new[] { typeof(Tech) });
        internal static bool Enabled { get; private set; }

        internal static List<TechInstance> Queue(Research research) =>
            (List<TechInstance>)QueueField.GetValue(research);

        internal static void RefreshEntries(IEnumerable<TechInstance> entries, bool selected)
        {
            var menu = ManagementMenu.Instance;
            if (menu == null || !(ScreenField?.GetValue(menu) is ResearchScreen screen)) return;
            foreach (var item in entries)
                screen.GetEntry(item.tech)?.QueueStateChanged(selected);
        }

        public static void TryApply(Harmony harmony)
        {
            if (!ModPresence.IsAssemblyLoaded("ResearchQueue") || !ModPresence.TypeExists(ResearchQueueType))
                return;

            try
            {
                var type = AccessTools.TypeByName(StateType);
                var state = type == null ? null : AccessTools.Method(type, "ProcessResearchState",
                    new[] { typeof(List<string>), typeof(List<string>), typeof(string) });
                var click = AccessTools.Method(typeof(ResearchEntry), "OnResearchClicked");
                var cancel = AccessTools.Method(typeof(ResearchEntry), "OnResearchCanceled");
                if (state == null || click == null || cancel == null || QueueField == null || AddTech == null)
                    throw new MissingMemberException("Research Queue or ONI Together hooks have changed.");

                var hooks = typeof(ResearchQueueClientRedirectPatches);
                harmony.Patch(state, prefix: new HarmonyMethod(hooks, nameof(ResearchQueueClientRedirectPatches.BeforeState)),
                    postfix: new HarmonyMethod(hooks, nameof(ResearchQueueClientRedirectPatches.AfterState)));
                harmony.Patch(click, prefix: new HarmonyMethod(hooks, nameof(ResearchQueueClientRedirectPatches.Click))
                    { priority = Priority.First });
                harmony.Patch(cancel, prefix: new HarmonyMethod(hooks, nameof(ResearchQueueClientRedirectPatches.Cancel))
                    { priority = Priority.First });
                Enabled = true;
                Debug.Log("[MultiplayerCompatPatch] Research Queue sync enabled.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MultiplayerCompatPatch] Research Queue sync disabled: " + e);
            }
        }
    }
}
