namespace TheSailOS.Core.History;

/// <summary>What has become of a file since a moment.</summary>
public enum PastState
{
    Same,
    Changed,

    /// <summary>It is not there any more, or it has another name.</summary>
    Gone,
}
