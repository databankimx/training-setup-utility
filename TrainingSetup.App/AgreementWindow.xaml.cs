#region Using Directives
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using TrainingSetup.App.Licensing;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// Shows the license and responsibilities text. The learner must agree before the utility runs.
/// </summary>
public partial class AgreementWindow : Window
{
    #region Constructors
    /// <summary>
    /// Creates the window and fills it with the agreement text.
    /// </summary>
    public AgreementWindow()
    {
        InitializeComponent();

        var document = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14,
        };

        // Consecutive bullet lines share one list, so each bullet's wrapped lines line up with its first line.
        System.Windows.Documents.List? bullets = null;
        foreach (var line in AgreementText.Lines)
        {
            if (AgreementText.IsBullet(line))
            {
                bullets ??= AddList(document);
                bullets.ListItems.Add(new ListItem(new Paragraph(new Run(AgreementText.BulletText(line)))));
                continue;
            }

            bullets = null;
            document.Blocks.Add(AgreementText.IsHeading(line) ? Heading(line) : Body(line));
        }

        AgreementViewer.Document = document;
    }
    #endregion

    #region Private Methods
    // A section heading: larger, bold, and in small caps, so the lowercase letters are small capitals.
    private static Paragraph Heading(string text)
    {
        var paragraph = new Paragraph(new Run(text))
        {
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 14, 0, 8),
        };
        Typography.SetCapitals(paragraph, FontCapitals.SmallCaps);
        return paragraph;
    }

    // An ordinary paragraph.
    private static Paragraph Body(string text) =>
        new Paragraph(new Run(text)) { Margin = new Thickness(0, 0, 0, 8) };

    // A bulleted list that is added to the document.
    private static System.Windows.Documents.List AddList(FlowDocument document)
    {
        var list = new System.Windows.Documents.List
        {
            MarkerStyle = TextMarkerStyle.Disc,
            Margin = new Thickness(0, 0, 0, 8),
        };
        document.Blocks.Add(list);
        return list;
    }
    #endregion

    #region Event Handlers
    // The learner agreed, so the window closes with a true result.
    private void Agree_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    // The learner declined, so the window closes and the utility does not run.
    private void Exit_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    #endregion
}
