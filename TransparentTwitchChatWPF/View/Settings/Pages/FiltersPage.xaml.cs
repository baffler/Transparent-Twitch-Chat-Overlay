using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// Whose messages to show, highlight and hide.
/// </summary>
public partial class FiltersPage : UserControl
{
    private readonly SettingsDraft _draft;
    private readonly Func<string, Task<string>> _findPatternProblem;

    /// <param name="findPatternProblem">
    /// Asks the browser if it accepts a regular expression. Returns what's wrong with it, an empty text if it's fine,
    /// or null if there's no browser to ask.
    /// </param>
    public FiltersPage(SettingsDraft draft, Func<string, Task<string>> findPatternProblem)
    {
        InitializeComponent();
        DataContext = _draft = draft;
        _findPatternProblem = findPatternProblem;
    }

    public void AddTypedNames()
    {
        MyList.AddTypedNames();
        BlockedPeople.AddTypedNames();
    }

    /// <summary>
    /// Checks the blocked words and shows what's wrong with them. NativeChat can't start with a pattern it can't read.
    /// </summary>
    public async Task<bool> CheckBlockedWordsAsync()
    {
        string pattern = _draft.BlockedWords;
        string problem = pattern.Length == 0 ? string.Empty : await FindProblemAsync(pattern);

        if (pattern == _draft.BlockedWords) // Not changed again while checking
            BlockedWordsRow.Error = problem.Length == 0 ? string.Empty : $"This can't be used: {problem}";

        return problem.Length == 0;
    }

    private async Task<string> FindProblemAsync(string pattern)
    {
        // JavaScript and .NET don't accept the same patterns, so the browser that runs it has the last word.
        if (_findPatternProblem != null && await _findPatternProblem(pattern) is string problem)
            return problem;

        try
        {
            _ = new Regex(pattern);
            return string.Empty;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }

    private async void BlockedWords_TextChanged(object sender, TextChangedEventArgs e)
    {
        await CheckBlockedWordsAsync();
    }
}
