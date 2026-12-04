using System;
using System.Linq;

namespace Birko.Telemetry;

/// <summary>
/// The readable type names store spans and metrics carry (TASK-1064): <c>AsyncInMemoryStore&lt;Order&gt;</c>, with no
/// namespace, generic arity or assembly-qualified arguments. <c>Type.FullName</c> of a closed generic carries every
/// argument's assembly, version and public key token, which is what a dashboard showed for a store wrapped through its
/// interface.
/// </summary>
internal static class StoreTypeNames
{
    public static string Readable(Type type)
    {
        if (type.IsArray)
            return Readable(type.GetElementType()!) + "[" + new string(',', type.GetArrayRank() - 1) + "]";

        if (!type.IsGenericType)
            return type.Name;

        var name = type.Name;
        var tick = name.IndexOf('`');
        if (tick >= 0)
            name = name.Substring(0, tick);
        return name + "<" + string.Join(", ", type.GetGenericArguments().Select(Readable)) + ">";
    }
}
