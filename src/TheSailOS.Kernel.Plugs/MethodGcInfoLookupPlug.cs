using Cosmos.Build.API.Attributes;
using static Cosmos.Kernel.Core.Runtime.GcInfo.MethodGcInfoLookup;

namespace TheSailOS.Kernel.Plugs;

/// <summary>Lets Cosmos use <see cref="MethodIndex"/>. Look after an update whether Cosmos has got an index itself.</summary>
[Plug("Cosmos.Kernel.Core.Runtime.GcInfo.MethodGcInfoLookup")]
internal static class MethodGcInfoLookupPlug
{
    [PlugMember]
    internal static bool TryGetMethodCFI(nuint ip, out MethodCFIInfo info) => MethodIndex.TryFind(ip, out info);
}
