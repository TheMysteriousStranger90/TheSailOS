#pragma warning disable IDE0130 // The name has to be the one of .NET.
namespace Internal.Runtime;
#pragma warning restore IDE0130

/// <summary>Stands for the description of a type in .NET, which is internal. The patcher compares names.</summary>
internal struct MethodTable
{
#pragma warning disable CS0649 // The runtime has made it.
    /// <summary>The size of an element, for arrays and texts.</summary>
    public ushort ComponentSize;
#pragma warning restore CS0649
}
