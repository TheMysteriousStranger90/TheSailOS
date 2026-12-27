#pragma warning disable IDE0130 // The name has to be the one of Cosmos.
namespace Cosmos.Kernel.Core.Runtime.GcInfo;
#pragma warning restore IDE0130

/// <summary>Stands for the class of the same name in Cosmos, which is internal. The patcher compares names.</summary>
internal static unsafe class MethodGcInfoLookup
{
    /// <summary>What the kernel file says about a method. The fields have to be in the same order as in Cosmos.</summary>
    internal struct MethodCFIInfo
    {
        /// <summary>Where the code begins.</summary>
        public nuint MethodStart;

        /// <summary>Where it ends.</summary>
        public nuint MethodEnd;

        /// <summary>What to do with exceptions, or nothing.</summary>
        public byte* pLSDA;

        /// <summary>The record that many methods share.</summary>
        public byte* pCIE;

        /// <summary>How the registers of the caller are found.</summary>
        public byte* pFDEInstrs;

        /// <summary>The end of that.</summary>
        public byte* pFDEInstrsEnd;
    }
}
