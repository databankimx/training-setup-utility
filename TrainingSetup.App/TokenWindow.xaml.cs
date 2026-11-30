#region Using Directives
using System.Windows;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// Asks for a token and keeps it in a password box, so it is not shown on screen. The caller saves it.
/// </summary>
public partial class TokenWindow : Window
{
    #region Constructors
    /// <summary>
    /// Creates the window.
    /// </summary>
    /// <param name="title">The window title.</param>
    /// <param name="prompt">What the token is for and where it is saved.</param>
    public TokenWindow(string title, string prompt)
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = prompt;
    }
    #endregion

    #region Properties
    /// <summary>
    /// The token the learner entered, without surrounding spaces.
    /// </summary>
    public string Secret => SecretBox.Password.Trim();
    #endregion

    #region Event Handlers
    // Closes with a true result when a token was entered.
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SecretBox.Password))
        {
            ErrorText.Text = "Enter a token to save.";
            return;
        }

        DialogResult = true;
    }

    // Closes without saving anything.
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    #endregion
}
