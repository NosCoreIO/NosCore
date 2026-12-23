//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RuneCarvingService;

namespace NosCore.Data.Dto;

// IsNewest marks the rune the last carving added or raised, the one a Rune Solvent lowers.
public sealed record CarvedRune(RuneType Type, byte Level, bool IsNewest);
