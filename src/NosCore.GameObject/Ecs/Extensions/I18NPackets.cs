//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System;

namespace NosCore.GameObject.Ecs.Extensions;

public static class I18NPackets
{
    public static MsgiPacket Msgi(MessageType type, Game18NConstString message) => new()
    {
        Type = type,
        Message = message
    };

    public static MsgiPacket Msgi(MessageType type, Game18NConstString message, byte argumentType,
        params object[] arguments)
    {
        var packet = Msgi(type, message);
        packet.ArgumentType = argumentType;
        AddArguments(packet.Game18NArguments, arguments);
        return packet;
    }

    public static Msgi2Packet Msgi2(MessageType type, Game18NConstString message, byte argumentType,
        params object[] arguments)
    {
        var packet = new Msgi2Packet
        {
            Type = type,
            Message = message,
            ArgumentType = argumentType,
            Game18NArguments = new Game18NArguments(Math.Max(1, arguments.Length))
        };
        AddArguments(packet.Game18NArguments, arguments);
        return packet;
    }

    public static InfoiPacket Infoi(Game18NConstString message) => new()
    {
        Message = message
    };

    public static InfoiPacket Infoi(Game18NConstString message, byte argumentType, params object[] arguments)
    {
        var packet = Infoi(message);
        packet.ArgumentType = argumentType;
        AddArguments(packet.Game18NArguments, arguments);
        return packet;
    }

    public static Infoi2Packet Infoi2(Game18NConstString message, byte argumentType, params object[] arguments)
    {
        var packet = new Infoi2Packet
        {
            Message = message,
            ArgumentType = argumentType
        };
        AddArguments(packet.Game18NArguments, arguments);
        return packet;
    }

    public static ModaliPacket Modali(byte type, Game18NConstString message) => new()
    {
        Type = type,
        Message = message
    };

    public static ModaliPacket Modali(byte type, Game18NConstString message, byte argumentType,
        params object[] arguments)
    {
        var packet = Modali(type, message);
        packet.ArgumentType = argumentType;
        AddArguments(packet.Game18NArguments, arguments);
        return packet;
    }

    private static void AddArguments(Game18NArguments target, object[] arguments)
    {
        foreach (var argument in arguments)
        {
            target.Add(argument);
        }
    }
}
