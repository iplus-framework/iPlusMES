using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using gip.core.autocomponent;
using gip.core.datamodel;

namespace gip.iplus.client.avui.Desktop
{
    /// <summary>
    /// Automatic logout of the logged in user after a period of inactivity (no mouse, keyboard, touch or stylus input).
    /// The timeout is configured via the appSetting "AutoLogoutMinutes" (in minutes, 0 or missing = disabled) in the
    /// client configuration (App.Fork.config / App.NuGet.config, copied as <ApplicationName>.dll.config).
    /// On timeout the MainWindow is closed, which performs the regular logout path
    /// (MainWindow.OnClosing -> ACDeInit -> App.ShutdownApplication) and shuts the application down.
    /// Afterwards the application is restarted, so that the login window is displayed again.
    /// Avalonia implementation notes (compared to the WPF version in gip.mes.client\AutoLogout.cs):
    ///   - Avalonia has no global InputManager. Input activity is tracked by subscribing to the routed input
    ///     events of every open TopLevel (window). Avalonia delivers touch and stylus input through the unified
    ///     pointer events, so no extra handling is needed. Windows opened after Init (dialogs, message boxes)
    ///     are picked up on the next timer tick.
    ///   - Avalonia's Application has no OnExit like WPF. The restart is therefore done in Program.Main
    ///     (finally-block) via <see cref="OnExit"/> after the desktop lifetime has finished.
    /// Usage in the client's Program class:
    ///   - before starting the app: <c>App.AfterMainWindowShown = AutoLogout.Init;</c>
    ///   - in the finally-block of Main: <c>AutoLogout.OnExit();</c>
    /// </summary>
    public static class AutoLogout
    {
        const string DefaultAppSettingName = "AutoLogoutMinutes";

        static DispatcherTimer _Timer;
        static DateTime _LastUserInput;
        static int _LogoutMinutes = 0;
        static bool _RestartAfterAutoLogout = false;
        static readonly HashSet<TopLevel> _SubscribedTopLevels = new HashSet<TopLevel>();

        /// <summary>
        /// Initializes the inactivity tracking. Reads the timeout from the appSettings of the client configuration.
        /// Does nothing if the appSetting is missing, unparsable or less than 1 minute.
        /// Must be called on the UI thread after the MainWindow was created and shown.
        /// </summary>
        /// <param name="appSettingName">Name of the appSetting that holds the timeout in minutes.</param>
        public static void Init(string appSettingName = DefaultAppSettingName)
        {
            if (_Timer != null)
                return;
            if (!int.TryParse(ConfigurationManager.AppSettings[appSettingName], out _LogoutMinutes) || _LogoutMinutes <= 0)
                return;

            _LastUserInput = DateTime.Now;
            SubscribeTopLevels();
            _Timer = new DispatcherTimer(TimeSpan.FromMinutes(1), DispatcherPriority.Background, Timer_Tick);
            _Timer.Start();
        }

        static void SubscribeTopLevels()
        {
            if (!(Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop))
                return;

            // Drop windows that were closed in the meantime, then track input on all open windows
            // (including dialogs/message boxes opened after Init).
            _SubscribedTopLevels.RemoveWhere(w => !desktop.Windows.Contains(w));
            foreach (Window window in desktop.Windows)
                SubscribeTopLevel(window);
        }

        static void SubscribeTopLevel(TopLevel topLevel)
        {
            if (topLevel == null || !_SubscribedTopLevels.Add(topLevel))
                return;
            // handledEventsToo: true so that input a control has already marked as handled
            // (scrolling, text boxes, ...) still counts as user activity.
            topLevel.AddHandler(InputElement.PointerMovedEvent, TopLevel_Input, RoutingStrategies.Bubble, true);
            topLevel.AddHandler(InputElement.PointerPressedEvent, TopLevel_Input, RoutingStrategies.Bubble, true);
            topLevel.AddHandler(InputElement.PointerReleasedEvent, TopLevel_Input, RoutingStrategies.Bubble, true);
            topLevel.AddHandler(InputElement.PointerWheelChangedEvent, TopLevel_Input, RoutingStrategies.Bubble, true);
            topLevel.AddHandler(InputElement.KeyDownEvent, TopLevel_Input, RoutingStrategies.Bubble, true);
            topLevel.AddHandler(InputElement.KeyUpEvent, TopLevel_Input, RoutingStrategies.Bubble, true);
            topLevel.AddHandler(InputElement.TextInputEvent, TopLevel_Input, RoutingStrategies.Bubble, true);
        }

        static void TopLevel_Input(object sender, RoutedEventArgs e)
        {
            _LastUserInput = DateTime.Now;
        }

        static void Timer_Tick(object sender, EventArgs e)
        {
            // Only logout if a user is logged in, otherwise don't count the waiting time on the login window
            if (ACRoot.SRoot == null)
            {
                _LastUserInput = DateTime.Now;
                return;
            }

            // Track input on windows that were opened after Init (dialogs, message boxes, ...)
            SubscribeTopLevels();

            if ((DateTime.Now - _LastUserInput).TotalMinutes < _LogoutMinutes)
                return;

            _Timer.Stop();
            _RestartAfterAutoLogout = true;

            if (ACRoot.SRoot.Messages != null)
                ACRoot.SRoot.Messages.LogMessage(eMsgLevel.Info, "AutoLogout.Timer_Tick", "0", String.Format("Automatic logout due to user inactivity after {0} minute(s).", _LogoutMinutes));

            // Closing the MainWindow performs the regular logout (MainWindow.OnClosing -> ACDeInit)
            // and shuts the application down (App.ShutdownApplication). Program.Main restarts the
            // application afterwards (AutoLogout.OnExit), so that the login window is displayed again.
            Dispatcher.UIThread.Post(() =>
            {
                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null)
                    desktop.MainWindow.Close();
            }, DispatcherPriority.Normal);
        }

        /// <summary>
        /// Must be called at the end of Program.Main (after the desktop lifetime has finished). Restarts the
        /// application (with its original command line arguments) if the application was terminated by an
        /// automatic logout, so that the login window is displayed again.
        /// </summary>
        public static void OnExit()
        {
            if (!_RestartAfterAutoLogout)
                return;
            _RestartAfterAutoLogout = false;

            try
            {
                // Assembly.Location of the entry assembly points to the managed .dll, which cannot be
                // used to start a new process (the started process crashes immediately). Environment.ProcessPath
                // returns the executable (.exe) that was launched.
                string exePath = System.Environment.ProcessPath;
                if (String.IsNullOrEmpty(exePath))
                    exePath = System.Reflection.Assembly.GetEntryAssembly().Location;

                ProcessStartInfo startInfo = new ProcessStartInfo(exePath);
                startInfo.UseShellExecute = true;
                startInfo.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                string[] cmLineArg = System.Environment.GetCommandLineArgs();
                if (cmLineArg.Length > 1)
                    startInfo.Arguments = String.Join(" ", cmLineArg.Skip(1).Select(a => a.Contains(" ") ? "\"" + a + "\"" : a));
                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                try
                {
                    if (ACRoot.SRoot != null && ACRoot.SRoot.Messages != null)
                        ACRoot.SRoot.Messages.LogException("AutoLogout.OnExit", "0", "Restarting the application failed: " + ex.Message);
                }
                catch { }
            }
        }
    }
}
