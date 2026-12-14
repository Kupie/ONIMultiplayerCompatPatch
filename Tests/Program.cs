using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using MultiplayerCompatPatch.ResearchQueueCompat;
using ONI_Together.Networking;
using ONI_Together.Networking.Packets.Architecture;
using ONI_Together.Networking.Packets.World;
using ONI_Together.Patches.World;
using ONI_Together_API;
using ONI_Together_API.Networking;
using PeterHan.ResearchQueue;
using UnityEngine;

var harmony = new Harmony("test.together");
harmony.CreateClassProcessor(typeof(ResearchEntryPatch)).Patch();
harmony.CreateClassProcessor(typeof(ResearchPatch)).Patch();
var rq = new Harmony("test.researchqueue");
foreach (string method in new[] { "OnResearchClicked", "OnResearchCanceled" })
    rq.Patch(AccessTools.Method(typeof(ResearchEntry), method), new HarmonyMethod(typeof(ResearchQueuePatches), "Prefix"));
ResearchQueueCompatPatches.TryApply(new Harmony("test.compat"));

var host = new Research();
var client = Research.Instance = new Research();
var screen = ManagementMenu.Instance.researchScreen;
foreach (var id in "ABCDE") Db.Get().items.Add(id.ToString(), new Tech(id.ToString()));
Tech T(string id) => Db.Get().Get(id);
T("A").unlockedTech.Add(T("B"));
T("B").unlockedTech.Add(T("C"));

static IPacket RoundTrip(IPacket packet)
{
    using var stream = new MemoryStream();
    packet.Serialize(new BinaryWriter(stream));
    stream.Position = 0;
    var copy = (IPacket)Activator.CreateInstance(packet.GetType());
    copy.Deserialize(new BinaryReader(stream));
    return copy;
}

static string Order(Research research) => string.Concat(research.queuedTech.Select(i => i.tech.Id));
void Check(string expected)
{
    foreach (var peer in new[] { client, host })
        if (Order(peer) != expected || peer.Active?.Id != peer.queuedTech.FirstOrDefault()?.tech.Id)
            throw new Exception($"Expected {expected}, got {Order(peer)}, active {peer.Active?.Id}");
    if (ResearchQueuePatches.Clicks != 0 || ResearchStatePacket.IsApplying)
        throw new Exception("Local mutation or leaked state");
}

void Click(string id, string expected, bool shift = false, bool cancel = false)
{
    Input.Shift = shift;
    var before = Order(client);
    if (cancel) screen.GetEntry(T(id)).OnResearchCanceled();
    else screen.GetEntry(T(id)).OnResearchClicked();
    if (Order(client) != before || PacketSenderAPI.Requests.Count != 1)
        throw new Exception("Client changed before host reply or request count incorrect");
    Research.Instance = host;
    SessionInfoAPI.IsHost = true;
    PacketSender.State = null;
    RoundTrip(PacketSenderAPI.Requests.Dequeue()).OnDispatched();
    Research.Instance = client;
    SessionInfoAPI.IsHost = false;
    RoundTrip(PacketSender.State).OnDispatched();
    Check(expected);
}

Click("A", "A");
Click("B", "AB", true);
Click("C", "ABC", true);
Click("D", "ABCD", true);
Click("A", "D", cancel: true);
Click("D", "", true);
Click("D", "D");
Click("A", "A");
Click("A", "");
// Late join, including a clicked target distinct from the first active prerequisite.
Research.Instance = host;
SessionInfoAPI.IsHost = true;
foreach (var id in new[] { "D", "A", "B", "C" }) host.queuedTech.Add(host.GetOrAdd(T(id)));
host.SetActiveResearch(T("C"), false);
PacketSender.State.UnlockedTechIds.Add("E");
SessionInfoAPI.IsHost = false;
Research.Instance = client;
RoundTrip(PacketSender.State).OnDispatched();
Check("DABC");
if (!T("E").IsComplete() || !screen.GetEntry(T("B")).Selected) throw new Exception("Join state");
Click("B", "DA", true);
SessionInfoAPI.InSession = false;
screen.GetEntry(T("A")).OnResearchClicked();
SessionInfoAPI.InSession = SessionInfoAPI.IsHost = true;
screen.GetEntry(T("D")).OnResearchClicked();
if (ResearchQueuePatches.Clicks != 2 || PacketSenderAPI.Requests.Count != 0)
    throw new Exception("Offline/host click intercepted");
Console.WriteLine("Research sync checks passed.");
