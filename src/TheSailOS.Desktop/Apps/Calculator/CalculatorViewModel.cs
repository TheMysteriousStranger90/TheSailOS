using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Desktop.Localization;
using Evaluator = TheSailOS.Core.Applications.Calculator;

namespace TheSailOS.Desktop.Apps.Calculator;

/// <summary>Evaluates what is typed or clicked and remembers the last results.</summary>
public sealed partial class CalculatorViewModel(DesktopContext context) : ObservableObject
{
    private const int MaximumHistory = 30;

    public Localizer L => context.Localizer;

    /// <summary>Row by row.</summary>
    public IReadOnlyList<string> Keys { get; } =
    [
        "sqrt(", "(", ")", "C", "⌫",
        "sin(", "7", "8", "9", "/",
        "cos(", "4", "5", "6", "*",
        "ln(", "1", "2", "3", "-",
        "pi", "0", ".", "^", "+",
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    public partial string Expression { get; set; } = "";

    /// <summary>What is wrong with the expression, after Enter only.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>The result while the expression is typed, as soon as it has one.</summary>
    public string Preview
    {
        get
        {
            try
            {
                return Expression.Trim().Length == 0 ? "" : "= " + Evaluator.Format(Evaluator.Evaluate(Expression));
            }
            catch (FormatException)
            {
                return "";
            }
        }
    }

    /// <summary>The newest first.</summary>
    public ObservableCollection<Calculation> History { get; } = [];

    [RelayCommand]
    public void Press(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        Message = null;
        Expression = key switch
        {
            "C" => "",
            "⌫" => Expression[..Math.Max(0, Expression.Length - 1)],
            _ => Expression + key,
        };
    }

    [RelayCommand]
    public void Evaluate()
    {
        if (Expression.Trim().Length == 0)
        {
            return;
        }

        try
        {
            string result = Evaluator.Format(Evaluator.Evaluate(Expression));
            History.Insert(0, new Calculation(Expression.Trim(), result, new RelayCommand(() => Expression += result)));
            if (History.Count > MaximumHistory)
            {
                History.RemoveAt(MaximumHistory);
            }

            Message = null;
            Expression = result;
        }
        catch (FormatException exception)
        {
            Message = exception.Message;
        }
    }
}
