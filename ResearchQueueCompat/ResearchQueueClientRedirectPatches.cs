using System;
using System.Collections.Generic;
using ONI_Together_API;
using ONI_Together_API.Networking;
using UnityEngine;
using static MultiplayerCompatPatch.ResearchQueueCompat.ResearchQueueCompatPatches;

namespace MultiplayerCompatPatch.ResearchQueueCompat
{
    internal static class ResearchQueueClientRedirectPatches
    {
        // Both competing prefixes return bool. Harmony skips both after our first-priority
        // prefix returns false, so a client sends one request and never edits its own queue.
        public static bool Click(Tech ___targetTech) => Redirect(___targetTech, false);
        public static bool Cancel(Tech ___targetTech) => Redirect(___targetTech, true);

        private static bool Redirect(Tech tech, bool cancel)
        {
            if (!Enabled || !SessionInfoAPI.IsClient || tech == null || Research.Instance == null)
                return true;

            var action = cancel || Queue(Research.Instance).Exists(item => item.tech.Id == tech.Id)
                ? QueueAction.Remove
                : Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
                    ? QueueAction.Append : QueueAction.Replace;
            try
            {
                PacketSenderAPI.SendToHost(new ResearchQueueEditPacket(tech.Id, action));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MultiplayerCompatPatch] Research request failed: " + e);
            }
            return false;
        }

        // v0.8.2 clears the local queue, then rebuilds from only the clicked tech. Let it
        // clear old highlights and apply unlocks, but defer selection until the full queue
        // is ready. This method runs inside ResearchStatePacket.IsApplying even on join.
        public static void BeforeState(List<string> __1, ref string __2, out List<TechInstance> __state)
        {
            __state = null;
            var research = Research.Instance;
            if (!Enabled || SessionInfoAPI.IsHost || research == null || __1 == null) return;
            if (__1.Count == 0 && !string.IsNullOrEmpty(__2)) return; // active-only packet

            var items = new List<TechInstance>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in __1)
            {
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                var tech = Db.Get().Techs.TryGet(id);
                if (tech == null)
                {
                    Debug.LogWarning("[MultiplayerCompatPatch] Unknown queued research: " + id);
                    return;
                }
                items.Add(research.GetOrAdd(tech));
            }
            __state = items;
            __2 = string.Empty;
        }

        public static void AfterState(List<TechInstance> __state)
        {
            var research = Research.Instance;
            if (__state == null || research == null) return;

            var queue = Queue(research);
            queue.Clear();
            queue.AddRange(__state);
            // ResearchQueue removes the vanilla sort. The first queued item is active,
            // even when the packet's ActiveTechId was the last technology clicked.
            research.SetActiveResearch(queue.Count == 0 ? null : queue[0].tech, false);
            RefreshEntries(queue, true);
        }
    }
}
