using System;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using gip.core.autocomponent;
using gip.core.datamodel;

namespace gip.mes.client
{
    /// <summary>
    /// Automatic logout of the logged in user after a period of inactivity (no mouse, keyboard, touch or stylus input).
    /// The timeout is configured via the appSetting "AutoLogoutMinutes" (in minutes, 0 or missing = disabled) in the App.config of the client application.
    /// On timeout the MainWindow is closed, which performs the regular logout path (ACDeInit -> Environment.LogoutUser) and shuts the application down.
    /// Afterwards the application is restarted, so that the login window is displayed again.
    /// Usage in the client's App class:
    ///   - after the MainWindow was created and shown: <c>AutoLogout.Init();</c>
    ///   - at the end of <c>OnExit</c>: <c>AutoLogout.OnExit();</c>
    /// </summary>
    public static class AutoLogout
    {
        const string DefaultAppSettingName = "AutoLogoutMinutes";

        static DispatcherTimer _Timer;
        static DateTime _LastUserInput;
        static int _LogoutMinutes = 0;
        static bool _RestartAfterAutoLogout = false;

        /// <summary>
        /// Initializes the inactivity tracking. Reads the timeout from the appSettings of the App.config.
        /// Does nothing if the appSetting is missing, unparsable or less than 1 minute.
        /// </summary>
        /// <param name="appSettingName">Name of the appSetting that holds the timeout in minutes.</param>
        public static void Init(string appSettingName = DefaultAppSettingName)
        {
            if (_Timer != null)
                return;
            if (!int.TryParse(ConfigurationManager.AppSettings[appSettingName], out _LogoutMinutes) || _LogoutMinutes <= 0)
                return;

            _LastUserInput = DateTime.Now;
            InputManager.Current.PreProcessInput += InputManager_PreProcessInput;
            _Timer = new DispatcherTimer(TimeSpan.FromMinutes(1), DispatcherPriority.Background, Timer_Tick, Dispatcher.CurrentDispatcher);
            _Timer.Start();
        }

        static void InputManager_PreProcessInput(object sender, PreProcessInputEventArgs e)
        {
            if (e.StagingItem.Input == null)
                return;
            RoutedEvent routedEvent = e.StagingItem.Input.RoutedEvent;
            if (routedEvent == UIElement.MouseMoveEvent || routedEvent == UIElement.MouseDownEvent || routedEvent == UIElement.MouseUpEvent
                || routedEvent == UIElement.MouseWheelEvent
                || routedEvent == Keyboard.KeyDownEvent || routedEvent == Keyboard.KeyUpEvent
                // Touch screens: also track raw touch and stylus input (touch is not always promoted to mouse events)
                || routedEvent == UIElement.TouchDownEvent || routedEvent == UIElement.TouchUpEvent || routedEvent == UIElement.TouchMoveEvent
                || routedEvent == Stylus.StylusDownEvent || routedEvent == Stylus.StylusUpEvent || routedEvent == Stylus.StylusMoveEvent
                || routedEvent == Stylus.StylusInAirMoveEvent)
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
            if ((DateTime.Now - _LastUserInput).TotalMinutes < _LogoutMinutes)
                return;

            _Timer.Stop();
            InputManager.Current.PreProcessInput -= InputManager_PreProcessInput;
            _RestartAfterAutoLogout = true;

            if (ACRoot.SRoot.Messages != null)
                ACRoot.SRoot.Messages.LogMessage(eMsgLevel.Info, "AutoLogout.Timer_Tick", "0", String.Format("Automatic logout due to user inactivity after {0} minute(s).", _LogoutMinutes));

            // Closing the MainWindow performs the regular logout (ACDeInit -> Environment.LogoutUser) and shuts the application down.
            // OnExit restarts the application afterwards, so that the login window is displayed again.
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, (Action)delegate
            {
                if (Application.Current.MainWindow != null)
                    Application.Current.MainWindow.Close();
            });
        }

        /// <summary>
        /// Must be called at the end of Application.OnExit. Restarts the application (with its original command line arguments)
        /// if the application was terminated by an automatic logout, so that the login window is displayed again.
        /// </summary>
        public static void OnExit()
        {
            if (!_RestartAfterAutoLogout)
                return;
            _RestartAfterAutoLogout = false;

            try
            {
                // On .NET (Core) Assembly.Location of the entry assembly points to the managed .dll, which cannot be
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
