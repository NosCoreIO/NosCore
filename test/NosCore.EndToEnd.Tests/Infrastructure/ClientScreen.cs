//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // What a client's own windows show after the packets it received: the last one of each kind, and the bag cell by cell.
    public sealed class ClientScreen
    {
        // Windows that hold several packets of one kind, told apart by this property.
        private static readonly string[] KeyProperties = ["PetId", "PocketType", "Slot", "QuestSlot", "Type"];

        // The numbers that rightly differ after coming back.
        private static readonly Dictionary<string, string[]> Passing = new()
        {
            // Mates are numbered afresh at each login, recover on their own, and a partner's card comes off with the logout.
            // A pet still fighting may lose loyalty between the last window and the logout.
            ["ScpPacket"] = ["TransportId", "Hp", "Mp", "Loyalty"],
            ["ScnPacket"] = ["TransportId", "Hp", "Mp", "MorphId"],
            ["PinitPacket"] = ["VisualId", "Morph", "VNum", "Race", "Field6"],
            ["StatPacket"] = ["Hp", "Mp"],
            // Digestion can change the stored total between the last gauge update and logout.
            ["FoodPacket"] = ["FoodValue"],
            // The reputation shown while playing comes from fd.
            ["LevPacket"] = ["Reputation"],
            // Set on the quest that has just been handed out, whose text then opens.
            ["QuestSubPacket"] = ["QuestToShowInfo"],
            // Only a login says it here; while playing the titles come by title and titinfo.
            ["FishPacket"] = ["ShownTitleVNum", "EffectiveTitleVNum"],
        };

        private readonly Dictionary<string, object> _windows = new();

        private readonly HashSet<string> _kinds = [];

        private ClientScreen(IEnumerable<IPacket> received, long characterId)
        {
            foreach (var packet in received.Where(packet => IsOwn(packet, characterId)))
            {
                Show(packet);
            }
        }

        public static ClientScreen Of(IEnumerable<IPacket> received, long characterId) => new(received, characterId);

        // A mount, a costume form or a specialist card ends with the logout and takes its look, speed, stats and skills along.
        public bool IsTransformed => _windows.Values.OfType<CModePacket>().Any(look => look.Morph != 0);

        // Where this client, which played on, shows something else than one that has just logged in. Only what a login sends is compared.
        public IReadOnlyList<string> DifferencesFrom(ClientScreen loggedIn, IReadOnlySet<Type> ignored)
        {
            var ignoredKinds = ignored.Select(type => type.Name).ToHashSet();
            return _windows.Keys.Union(loggedIn._windows.Keys)
                .Where(window => loggedIn._kinds.Contains(KindOf(window)) && !ignoredKinds.Contains(KindOf(window)))
                .Order()
                .SelectMany(window => Compare(window, loggedIn._windows.GetValueOrDefault(window), _windows.GetValueOrDefault(window)))
                .ToList();
        }

        private static IEnumerable<string> Compare(string window, object? loggedIn, object? played)
        {
            if (loggedIn == null || played == null)
            {
                return [$"{window}: {(played == null ? "only shown after coming back" : "gone after coming back")}"];
            }

            var passing = Passing.GetValueOrDefault(KindOf(window), []);
            return PacketAssert.Differences(loggedIn, played)
                .Where(difference => !passing.Contains(FieldOf(difference)))
                .Select(difference => $"{window}: {difference}");
        }

        private void Show(IPacket packet)
        {
            _kinds.Add(packet.GetType().Name);
            switch (packet)
            {
                // A player without mates is only told this at login.
                case PclearPacket:
                    _kinds.UnionWith([nameof(ScpPacket), nameof(ScnPacket)]);
                    Close(nameof(ScpPacket));
                    Close(nameof(ScnPacket));
                    break;
                case InvPacket bag:
                    _kinds.Add(nameof(IvnSubPacket));
                    Close($"{nameof(IvnSubPacket)} {bag.Type} ");
                    Fill(bag.Type, bag.IvnSubPackets);
                    break;
                case IvnPacket cells:
                    Fill(cells.Type, cells.IvnSubPackets);
                    break;
                case QstlistPacket quests:
                    _kinds.Add(nameof(QuestSubPacket));
                    Close($"{nameof(QuestSubPacket)} ");
                    foreach (var quest in (quests.QuestSubPackets ?? []).OfType<QuestSubPacket>())
                    {
                        _windows[$"{nameof(QuestSubPacket)} {quest.QuestSlot}"] = quest;
                    }

                    break;
                case QstiPacket { QuestSubPacket: { } progress }:
                    _windows[$"{nameof(QuestSubPacket)} {progress.QuestSlot}"] = progress;
                    break;
                case TitlePacket titles:
                    _windows[nameof(TitlePacket)] = new TitlePacket { Data = (titles.Data ?? []).OrderBy(title => title?.TitleId).ToList() };
                    break;
                // A party ends when its players leave.
                case PinitPacket panel:
                    var mates = (panel.PinitSubPackets ?? []).Where(member => member?.VisualType != VisualType.Player).ToList();
                    _windows[nameof(PinitPacket)] = new PinitPacket { GroupSize = mates.Count, PinitSubPackets = mates };
                    break;
                // Each card has its icon, and no time left takes it down.
                case BfPacket { Buff: { } buff }:
                    var icon = $"{nameof(BfPacket)} {buff.BuffId}";
                    if (buff.Duration == 0)
                    {
                        _windows.Remove(icon);
                    }
                    else
                    {
                        _windows[icon] = packet;
                    }

                    break;
                default:
                    _windows[WindowOf(packet)] = packet;
                    break;
            }
        }

        private void Fill(PocketType pocket, IEnumerable<IvnSubPacket?>? cells)
        {
            foreach (var cell in (cells ?? []).OfType<IvnSubPacket>())
            {
                var window = $"{nameof(IvnSubPacket)} {pocket} {cell.Slot}";
                if (cell.VNum <= 0)
                {
                    _windows.Remove(window);
                }
                else
                {
                    // The fields at the end of a cell are left out when they are empty.
                    _windows[window] = new IvnSubPacket
                    {
                        Slot = cell.Slot, VNum = cell.VNum, IsLimited = cell.IsLimited, RareAmount = cell.RareAmount,
                        UpgradeDesign = cell.UpgradeDesign ?? 0, SecondUpgrade = cell.SecondUpgrade ?? 0,
                        RuneLevel = cell.RuneLevel ?? 0, ShellLevel = cell.ShellLevel ?? 0
                    };
                }
            }
        }

        private void Close(string windows)
        {
            foreach (var window in _windows.Keys.Where(window => window.StartsWith(windows, StringComparison.Ordinal)).ToList())
            {
                _windows.Remove(window);
            }
        }

        private static string FieldOf(string difference) => difference.Split(':')[0].Split('.')[^1];

        private static string KindOf(string window) => window.Split(' ')[0];

        // The attack type a stat window opens with is a value, not a window of its own.
        private static string WindowOf(IPacket packet) => packet is ScPacket
            ? nameof(ScPacket)
            : string.Join(' ', KeyProperties.Select(name => Value(packet, name)).OfType<object>().Prepend(packet.GetType().Name));

        private static bool IsOwn(IPacket packet, long characterId) => Value(packet, "VisualId") is not { } id
            || (Convert.ToInt64(id, CultureInfo.InvariantCulture) == characterId && Value(packet, "VisualType") is null or VisualType.Player);

        private static object? Value(IPacket packet, string property) => packet.GetType().GetProperty(property)?.GetValue(packet);
    }
}
