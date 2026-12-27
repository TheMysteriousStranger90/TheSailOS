namespace TheSailOS.Core.Applications.Web;

internal readonly record struct CssDeclaration(CssProperty Property, string Value, bool IsImportant);
