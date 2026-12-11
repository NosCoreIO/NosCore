//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs;

public delegate TResult ComponentReader<T, out TResult>(in T component) where T : struct;

public delegate void ComponentWriter<T, in TValue>(ref T component, TValue value) where T : struct;

public delegate void ComponentChange<T>(ref T component) where T : struct;
