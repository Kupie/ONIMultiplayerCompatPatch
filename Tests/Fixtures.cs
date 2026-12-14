// Minimal substitutes for Unity, ONI and transport. Together's packet and two
// Harmony patches are compiled directly from the selected checkout.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using ONI_Together.Networking.Packets.Architecture;
using ONI_Together.Networking.Packets.World;
using ONI_Together_API;

namespace Shared.Profiling { static class Profiler { public static IDisposable Scope() => null; } }
namespace UnityEngine
{
    enum KeyCode { LeftShift, RightShift }
    static class Input
    {
        public static bool Shift;
        public static bool GetKey(KeyCode key) => Shift;
    }
    static class Debug
    {
        public static void Log(string message) => Console.WriteLine(message);
        public static void LogWarning(string message) => throw new Exception(message);
    }
}
namespace ONI_Together.DebugTools
{
    static class DebugConsole
    {
        public static void Log(string message) { }
        public static void LogError(string message) => throw new Exception(message);
        public static void LogWarning(string message) => throw new Exception(message);
    }
}
namespace ONI_Together.Networking.Packets.Architecture
{
    public interface IPacket
    {
        void Serialize(BinaryWriter writer);
        void Deserialize(BinaryReader reader);
        void OnDispatched();
    }
}
namespace ONI_Together.Networking.Packets.World { class ResearchRequestPacket { public string TechId; } }
namespace ONI_Together.Networking
{
    static class MultiplayerSession
    {
        public static bool IsHost => SessionInfoAPI.IsHost;
        public static bool InActiveSession => SessionInfoAPI.InSession;
    }
    static class PacketSender
    {
        public static ResearchStatePacket State;
        public static void SendToHost(ResearchRequestPacket packet) => throw new Exception("Duplicate click");
        public static void SendToAllClients(ResearchStatePacket packet) => State = packet;
    }
}
namespace ONI_Together_API
{
    static class SessionInfoAPI
    {
        public static bool InSession = true, IsHost;
        public static bool IsClient => InSession && !IsHost;
    }
}
namespace ONI_Together_API.Networking
{
    static class PacketSenderAPI
    {
        public static readonly Queue<IPacket> Requests = new();
        public static void SendToHost(IPacket packet) => Requests.Enqueue(packet);
    }
}
namespace PeterHan.ResearchQueue
{
    static class ResearchQueuePatches
    {
        public static int Clicks;
        public static bool Prefix() { Clicks++; return false; }
    }
}
public enum GameHashes { ResearchComplete }
public class Game
{
    public static Game Instance = new();
    public void Trigger(int hash, Tech tech) { }
}
public class Db
{
    private static readonly Db instance = new();
    public static Db Get() => instance;
    public Db Techs => this;
    public Dictionary<string, Tech> items = new();
    public Tech Get(string id) => items.GetValueOrDefault(id);
    public Tech TryGet(string id) => Get(id);
}
public class Tech(string id)
{
    public string Id => id;
    public string Name => id;
    public List<Tech> unlockedTech = new();
    public bool IsComplete() => Research.Instance.Get(this).IsComplete();
}
public class TechInstance(Tech value)
{
    public Tech tech = value;
    private bool complete;
    public bool IsComplete() => complete;
    public void Purchased() => complete = true;
}
public class Research
{
    public static Research Instance;
    public List<TechInstance> queuedTech = new();
    private readonly Dictionary<Tech, TechInstance> items = new();
    public TechInstance GetOrAdd(Tech tech) => items.TryGetValue(tech, out var i) ? i : items[tech] = new(tech);
    public TechInstance Get(Tech tech) => GetOrAdd(tech);
    private void AddTechToQueue(Tech tech) => queuedTech.Add(GetOrAdd(tech));
    public Tech Active;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void SetActiveResearch(Tech tech, bool clearQueue)
    {
        if (clearQueue || tech == null) queuedTech.Clear();
        if (tech != null && queuedTech.Count == 0) AddTechToQueue(tech);
        Active = queuedTech.Count == 0 ? null : queuedTech[0].tech;
    }
}
public class ManagementMenu
{
    public static ManagementMenu Instance = new();
    public ResearchScreen researchScreen = new();
}
public class ResearchScreen
{
    private readonly Dictionary<Tech, ResearchEntry> entries = new();
    public ResearchEntry GetEntry(Tech tech) => entries.TryGetValue(tech, out var e) ? e : entries[tech] = new(tech);
    public void SelectAllEntries(Tech tech, bool selected) => GetEntry(tech).QueueStateChanged(selected);
}
public class ResearchEntry(Tech tech)
{
    public Tech targetTech = tech;
    public bool Selected;
    public void QueueStateChanged(bool value) => Selected = value;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnResearchClicked() => throw new Exception("Unpatched click");
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void OnResearchCanceled() => throw new Exception("Unpatched cancel");
}
