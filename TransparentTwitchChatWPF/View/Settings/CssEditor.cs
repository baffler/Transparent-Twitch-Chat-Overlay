using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using System.Windows;
using System.Windows.Media;
using System.Xml;

namespace TransparentTwitchChatWPF.View.Settings;

/// <summary>
/// A CSS text box with colors for a dark window. Bind Css, because the editor's own Text can't be bound.
/// </summary>
public class CssEditor : TextEditor
{
    public static readonly DependencyProperty CssProperty =
        DependencyProperty.Register(nameof(Css), typeof(string), typeof(CssEditor),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                (editor, e) => ((CssEditor)editor).ShowCss((string)e.NewValue ?? string.Empty)));

    private static IHighlightingDefinition _darkCss;

    public string Css { get => (string)GetValue(CssProperty); set => SetValue(CssProperty, value); }

    public CssEditor()
    {
        FontFamily = new FontFamily("Consolas");
        FontSize = 13;
        Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1B, 0x1B));
        Foreground = new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));
        BorderThickness = new Thickness(1);
        Padding = new Thickness(6);
        HorizontalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto;
        SyntaxHighlighting = _darkCss ??= LoadDarkCss();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        // SetCurrentValue keeps the binding.
        if (Css != Text) SetCurrentValue(CssProperty, Text);
    }

    private void ShowCss(string css)
    {
        if (Text != css) Text = css;
    }

    // The built-in colors are made for a white background. This changes a copy of them,
    // so the CSS editor for widgets keeps its own.
    private static IHighlightingDefinition LoadDarkCss()
    {
        using var stream = typeof(HighlightingManager).Assembly
            .GetManifestResourceStream("ICSharpCode.AvalonEdit.Highlighting.Resources.CSS-Mode.xshd");
        if (stream == null) return null;

        using var reader = XmlReader.Create(stream);
        IHighlightingDefinition css = HighlightingLoader.Load(reader, HighlightingManager.Instance);

        foreach (HighlightingColor color in css.NamedHighlightingColors)
        {
            color.Foreground = new SimpleHighlightingBrush(color.Name switch
            {
                "Comment" => Color.FromRgb(0x8A, 0xB0, 0x7A),
                "Property" => Color.FromRgb(0x9C, 0xDC, 0xFE),
                "Selector" or "Class" => Color.FromRgb(0xE0, 0xC0, 0x80),
                _ => Color.FromRgb(0xE0, 0xE0, 0xE0)
            });
        }

        return css;
    }
}
