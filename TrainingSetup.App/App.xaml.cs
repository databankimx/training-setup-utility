#region Using Directives
using System.Threading;
using System.Windows;
using TrainingSetup.App.Licensing;
using TrainingSetup.Core.Agreement;
#endregion

namespace TrainingSetup.App;

/// <summary>
/// The application class for the tutorial setup utility.
/// </summary>
public partial class App : Application
{
    #region Constants
    // The name of the lock that keeps a second copy of the utility from starting. The Local prefix limits it to this Windows session.
    private const string InstanceLockName = @"Local\DataBankIMX.TrainingSetupUtility";
    #endregion

    #region Fields
    // Holds the single-instance lock for as long as this copy runs.
    private Mutex? _instanceLock;

    // Whether this copy owns the lock, so only it releases the lock.
    private bool _ownsInstanceLock;
    #endregion

    #region Protected Methods
    /// <summary>
    /// Starts the window only when no other copy of the utility is running.
    /// </summary>
    /// <param name="e">The startup arguments.</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        // The elevated install pass runs in a second copy of the app. It skips the lock and the window, or it would be blocked by the first copy.
        if (e.Args.Length == 4 && e.Args[0] == "--install")
        {
            Shutdown(InstallMode.Run(e.Args[1], e.Args[2], e.Args[3]));
            return;
        }

        _instanceLock = new Mutex(true, InstanceLockName, out var createdNew);
        if (!createdNew)
        {
            _instanceLock.Dispose();
            _instanceLock = null;
            MessageBox.Show(
                "The Tutorial Setup Utility is already open. Switch to that window to continue.",
                "Already running",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _ownsInstanceLock = true;
        base.OnStartup(e);

        // The agreement window is the only window for a moment. With the default shutdown mode, closing it would end the app before the
        // main window exists, so the app stays up until the main window is shown.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // The utility runs only after the learner agrees to the license and responsibilities text. The agreement is kept, so the
        // learner is asked again only when the text changes.
        var agreements = new AgreementStore(AgreementStore.DefaultFolder);
        if (!agreements.IsAccepted(AgreementText.Hash))
        {
            if (new AgreementWindow().ShowDialog() != true)
            {
                Shutdown();
                return;
            }

            agreements.Accept(AgreementText.Hash, DateTimeOffset.Now);
        }

        var window = new MainWindow();
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }

    /// <summary>
    /// Releases the single-instance lock when the utility closes.
    /// </summary>
    /// <param name="e">The exit arguments.</param>
    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsInstanceLock)
        {
            _instanceLock?.ReleaseMutex();
        }

        _instanceLock?.Dispose();
        base.OnExit(e);
    }
    #endregion
}
