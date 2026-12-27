namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>What a script wants to know from the reader.</summary>
/// <param name="Kind">How it can be answered.</param>
/// <param name="Text">The words of the page.</param>
/// <param name="Value">What stands in the field at first.</param>
public sealed record PageQuestion(PageQuestionKind Kind, string Text, string Value = "");
