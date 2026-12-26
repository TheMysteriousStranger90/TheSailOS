using System.Windows.Input;

namespace TheSailOS.Desktop.Apps.Calculator;

/// <param name="Expression">What was calculated.</param>
/// <param name="Result">What came out.</param>
/// <param name="Use">Puts the result into the next expression.</param>
public sealed record Calculation(string Expression, string Result, ICommand Use);
