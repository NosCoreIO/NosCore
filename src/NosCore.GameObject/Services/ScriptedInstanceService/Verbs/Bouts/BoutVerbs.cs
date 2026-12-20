//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Bouts;

public sealed record CallFightersQuery(int Room);

public sealed record OpenBoutVerb(int Room);

public sealed record FightersStandingQuery(int Room);

public sealed record EndBoutVerb(int Room);
