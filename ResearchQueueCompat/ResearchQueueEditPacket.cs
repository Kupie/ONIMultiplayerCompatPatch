using System;
using System.Collections.Generic;
using System.IO;
using ONI_Together.Networking.Packets.Architecture;
using ONI_Together_API;
using UnityEngine;
using static MultiplayerCompatPatch.ResearchQueueCompat.ResearchQueueCompatPatches;

namespace MultiplayerCompatPatch.ResearchQueueCompat
{
    internal enum QueueAction : byte { Replace = 1, Append, Remove }

    public sealed class ResearchQueueEditPacket : IPacket
    {
        private string techId;
        private QueueAction action;

        public ResearchQueueEditPacket() { }

        internal ResearchQueueEditPacket(string id, QueueAction action)
        {
            techId = id;
            this.action = action;
        }

        public void Serialize(BinaryWriter writer)
        {
            writer.Write(techId ?? string.Empty);
            writer.Write((byte)action);
        }

        public void Deserialize(BinaryReader reader)
        {
            techId = reader.ReadString();
            action = (QueueAction)reader.ReadByte();
        }

        public void OnDispatched()
        {
            if (!Enabled || !SessionInfoAPI.InSession || !SessionInfoAPI.IsHost ||
                string.IsNullOrEmpty(techId)) return;

            try
            {
                var research = Research.Instance;
                var tech = Db.Get().Techs.TryGet(techId);
                if (research == null || tech == null || tech.IsComplete()) return;

                var queue = Queue(research);
                switch (action)
                {
                    case QueueAction.Replace:
                        RefreshEntries(queue, false);
                        research.SetActiveResearch(tech, true);
                        break;
                    case QueueAction.Append:
                        // ResearchQueue's prefix expands missing prerequisites in tier order.
                        if (!queue.Exists(item => item.tech.Id == techId))
                            AddTech.Invoke(research, new object[] { tech });
                        break;
                    case QueueAction.Remove:
                        var removed = new List<TechInstance>();
                        RemoveBranch(queue, tech, removed);
                        RefreshEntries(removed, false);
                        break;
                    default:
                        return;
                }

                // Publish once via Together's ResearchPatch, including for stale requests
                // so two peers removing the same tech cannot accidentally re-add it.
                if (action != QueueAction.Replace)
                    research.SetActiveResearch(queue.Count == 0 ? null : queue[0].tech, false);
                RefreshEntries(queue, true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MultiplayerCompatPatch] Research request failed on host: " + e);
            }
        }

        private static void RemoveBranch(List<TechInstance> queue, Tech tech, List<TechInstance> removed)
        {
            int index = queue.FindIndex(item => item.tech.Id == tech.Id);
            if (index < 0) return;
            removed.Add(queue[index]);
            queue.RemoveAt(index);
            foreach (var dependent in tech.unlockedTech)
                RemoveBranch(queue, dependent, removed);
        }
    }
}
