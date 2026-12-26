using System.Windows;
using System.Windows.Controls;

namespace TransparentTwitchChatWPF
{
    /// <summary>
    /// Asks for a widget's name, address, CSS and interaction setting, to add a new widget or edit one.
    /// </summary>
    public partial class Input_Custom : Window
    {
        /// <summary>
        /// Returns what's wrong with an address, or null if it can be used. The dialog stays open until it can.
        /// </summary>
        public Func<string, string> ValidateUrl { get; set; }

        public Input_Custom(string Url = "")
        {
            InitializeComponent();
            tbCustomCSS.SyntaxHighlighting = ICSharpCode.AvalonEdit.Highlighting.HighlightingManager.Instance.GetDefinition("CSS");
            txtUrl.Text = Url;
        }

        private void btnDialogOk_Click(object sender, RoutedEventArgs e)
        {
            string error = ValidateUrl?.Invoke(Url);

            if (error != null)
            {
                txtUrlError.Text = error;
                txtUrlError.Visibility = Visibility.Visible;
                txtUrl.Focus();
                return;
            }

            this.DialogResult = true;
        }

        private void txtUrl_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtUrlError != null)
                txtUrlError.Visibility = Visibility.Collapsed;
        }

        private void Window_ContentRendered(object sender, EventArgs e)
        {
            txtUrl.SelectAll();
            txtUrl.Focus();
        }

        public string Url
        {
            get { return txtUrl.Text.Trim(); }
            set { txtUrl.Text = value; }
        }

        public string DisplayName
        {
            get { return txtName.Text; }
            set { txtName.Text = value; }
        }

        public string CustomCSS
        {
            get { return tbCustomCSS.Text; }
            set { tbCustomCSS.Text = value; }
        }

        public bool AllowInteraction
        {
            get { return cbAllowInteraction.IsChecked ?? false; }
            set { cbAllowInteraction.IsChecked = value; }
        }
    }
}
