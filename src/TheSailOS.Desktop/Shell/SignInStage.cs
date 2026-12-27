namespace TheSailOS.Desktop.Shell;

public enum SignInStage
{
    /// <summary>The system runs from memory and has no passwords.</summary>
    Live,

    /// <summary>A new system disk without users.</summary>
    FirstUser,

    Password,

    /// <summary>The password was right but has to be changed.</summary>
    NewPassword,
}
