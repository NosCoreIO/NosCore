//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.Enumerations.I18N;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

public sealed record SayVerb(int Room, short VNum, Game18NConstString Line);

public sealed record DialogVerb(int Room, int Dialog, bool StandStill = false);

public sealed record ShowCountdownVerb(int Room, TimeSpan Length);

// A line the client holds, to the whole run or to one room; Value fills a line that takes one number.
public sealed record ClientMessageVerb(int? Room, Game18NConstString Message, long? Value = null);

// A client line for a room, kept for the next player to come in when nobody is there.
public sealed record AnnounceVerb(int Room, Game18NConstString Message);

// A line the client has no text for, in each player's own language, to the whole run or to one room.
public sealed record TextMessageVerb(int? Room, LanguageKey Message, object[] Arguments);

// A null objective starts the room's mission with an empty panel.
public sealed record ObjectiveVerb(int Room, LanguageKey? Objective);
