namespace TheSailOS.Core.Applications.Web;

public enum PageDisplay
{
    Inline,
    None,
    Block,
    ListItem,
    Table,
    TableGroup,
    TableRow,
    TableCell,

    /// <summary>A block whose children stand next to each other, if they are short enough.</summary>
    Row,
}
