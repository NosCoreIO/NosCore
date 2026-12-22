//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Packets;
using NosCore.Packets.Attributes;
using NosCore.Packets.ClientPackets.Chat;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.ReplyComparison.Tests;

[TestClass]
public class ReplyComparisonTests
{
    private const int Times = 5;

    private static readonly Serializer Writer = new(typeof(IPacket).Assembly.GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IPacket).IsAssignableFrom(type)));

    private static readonly GetPacket PickUp = new() { PickerType = VisualType.Player, PickerId = 1, VisualId = 2 };
    private static readonly MsgiPacket BagFull = new() { Message = Game18NConstString.NotEnoughSpace };
    private static readonly RestPacket Rest = new() { VisualType = VisualType.Player, VisualId = 9, IsSitting = true };

    [TestMethod]
    public void AReplyOnlyTheOfficialServerSendsIsReported() =>
        Assert.Contains("- `get Player` then `msgi NotEnoughSpace`",
            Section("The official server replies", Compare(Played(PickUp, BagFull), Played(PickUp))));

    [TestMethod]
    public void AReplyOnlyNosCoreSendsIsReported() =>
        Assert.Contains("- `get Player` then `msgi NotEnoughSpace`",
            Section("NosCore replies", Compare(Played(PickUp), Played(PickUp, BagFull))));

    [TestMethod]
    public void AReplyBothSendIsNotReported() =>
        Assert.DoesNotContain("`get Player`", Compare(Played(PickUp, BagFull), Played(PickUp, BagFull)));

    [TestMethod]
    public void WhatTheMapSendsAllTheTimeIsNoReply()
    {
        var busyMap = Played(PickUp).SelectMany(line => new[]
        {
            Line(line.Time - TimeSpan.FromMilliseconds(100), false, Rest),
            line,
            Line(line.Time + TimeSpan.FromMilliseconds(100), false, Rest),
        }).ToList();

        Assert.DoesNotContain("`rest`", Compare(busyMap, Played(PickUp)));
    }

    [TestMethod]
    public void WhatAScenariosNextActionBringsIsNotBlamedOnTheFirst()
    {
        var hurried = Played(PickUp).SelectMany(line => new[]
        {
            line,
            Line(line.Time + TimeSpan.FromMilliseconds(10), true, new SitPacket()),
            Line(line.Time + TimeSpan.FromMilliseconds(20), false, Rest),
        }).ToList();

        Assert.DoesNotContain("`get Player` then `rest`", Compare(Played(PickUp), hurried));
    }

    [TestMethod]
    public void AnActionNoRecordingHasIsListed() =>
        Assert.Contains($"- `get Player`, {Times} times",
            Section("Official actions no recording has", Compare(Played(PickUp), Played(new SitPacket()))));

    [TestMethod]
    public void WhatPlayersWriteStaysOutOfTheReport()
    {
        const string name = "Somebody";
        const long id = 424242;
        var spoken = new ClientSayPacket { Message = name };
        var report = Compare(
            [.. Played(spoken, new SayPacket { VisualType = VisualType.Player, VisualId = id, Message = name }), .. Played(new WhisperPacket { Message = name })],
            Played(spoken));

        Assert.Contains("then `say`", report);
        Assert.DoesNotContain(name, report);
        Assert.DoesNotContain($"{id}", report);
    }

    [TestMethod]
    public void AReplyAfterMidnightStillAnswersTheActionBeforeIt()
    {
        var lines = Capture.Read([$"[23:59:59.900] [World] [Client] {Writer.Serialize(PickUp)}", $"[00:00:00.100] [World] [Server] {Writer.Serialize(BagFull)}"]);

        Assert.AreEqual(TimeSpan.FromMilliseconds(200), lines[1].Time - lines[0].Time);
    }

    [TestMethod]
    public void ACommandInAnotherLanguageIsTheSameAction()
    {
        var names = new PacketNames();
        var headers = typeof(FriendInvitePacket).GetCustomAttributes<PacketHeaderAliasAttribute>().Select(alias => alias.Identification).ToList();

        Assert.IsNotEmpty(headers);
        Assert.IsTrue(headers.All(header => names.Action(header) == names.Action(Writer.Serialize(new FriendInvitePacket { CharacterName = "Somebody" }))));
    }

    [TestMethod]
    public void BothLoggersLinesAreRead()
    {
        var packet = Writer.Serialize(PickUp);
        var lines = Capture.Read([$"[20:44:13.633] [World] [Client] {packet}", $"20:44:13.633 \tS \tW \t{packet}", "=== session started ==="]);

        CollectionAssert.AreEqual(Enumerable.Repeat(new CapturedLine(new TimeSpan(0, 20, 44, 13, 633), true, packet), 2).ToList(), lines.ToList());
    }

    private static List<CapturedLine> Played(IPacket action, IPacket? reply = null) =>
        Enumerable.Range(1, Times).SelectMany(minute => new[]
        {
            Line(TimeSpan.FromMinutes(minute), true, action),
            reply == null ? default : Line(TimeSpan.FromMinutes(minute) + TimeSpan.FromMilliseconds(50), false, reply),
        }).Where(line => line.Packet != null).ToList();

    private static CapturedLine Line(TimeSpan time, bool fromClient, IPacket packet) => new(time, fromClient, Writer.Serialize(packet));

    private static string Compare(IReadOnlyList<CapturedLine> official, IReadOnlyList<CapturedLine> recorded) =>
        Report.Write(RatesOf(official), RatesOf(recorded));

    private static ReplyRates RatesOf(IReadOnlyList<CapturedLine> capture)
    {
        var rates = new ReplyRates(new PacketNames());
        rates.Add(capture);
        return rates;
    }

    private static string Section(string title, string report) =>
        report.Split("## ").Single(section => section.StartsWith(title, StringComparison.Ordinal));
}
