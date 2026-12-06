using System;
using System.Windows.Forms;
using System.Windows.Interop;
using Unosquare.FFME;

namespace SlideShowScreenSaver
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App
    {
        private void ApplicationStartup(object sender, System.Windows.StartupEventArgs e)
        {
            // Must be set before any MediaElement is created (before windows open)
            Library.FFmpegDirectory = AppDomain.CurrentDomain.BaseDirectory;

            Settings settings = new Settings();
            // The blurred backgrounds' adjusted values (from the Advanced window), over the original defaults
            BackgroundTuning.CaptureOriginalDefaults();
            BackgroundTuning.Load(settings);
            if (e.Args.Length == 0 || e.Args[0].ToLower().StartsWith("/s"))
            {
                foreach (Screen s in Screen.AllScreens)
                {
                    if (s.Equals(Screen.PrimaryScreen) == false)
                    {
                        Blackout window = new Blackout
                        {
                            Left = s.WorkingArea.Left,
                            Top = s.WorkingArea.Top,
                            Width = s.WorkingArea.Width,
                            Height = s.WorkingArea.Height
                        };
                        window.Show();
                    }
                    else
                    {
                        // s is the PrimaryScreen
                        MainWindow window = new MainWindow(settings, false);
                        window.Show();
                    }
                }
            }
            else if (e.Args[0].ToLower().StartsWith("/p"))
            {

                Int32 previewHandle = Convert.ToInt32(e.Args[1]);
                IntPtr pPreviewHnd = new IntPtr(previewHandle);
                RECT lpRect = new RECT();
                // ReSharper disable once UnusedVariable
                bool bGetRect = Win32API.GetClientRect(pPreviewHnd, ref lpRect);

                HwndSourceParameters sourceParams = new HwndSourceParameters("sourceParams")
                {
                    PositionX = 0,
                    PositionY = 0,
                    Height = lpRect.Bottom - lpRect.Top,
                    Width = lpRect.Right - lpRect.Left,
                    ParentWindow = pPreviewHnd,
                    WindowStyle = (int)(WindowStyles.WS_VISIBLE | WindowStyles.WS_CHILD | WindowStyles.WS_CLIPCHILDREN)
                };

                HwndSource winWPFContent = new HwndSource(sourceParams);
                MainWindow window = new MainWindow(settings, true);


                winWPFContent.Disposed += (_, _) => window.Close();
                winWPFContent.RootVisual = window.RootContainer;
            }
            else if (e.Args[0].ToLower().StartsWith("/tune"))
            {
                // Developer tool: adjust the blurred backgrounds' look on a photo (optionally given as the next argument)
                new TuneWindow(settings, e.Args.Length > 1 ? e.Args[1] : null).Show();
            }
            else if (e.Args[0].ToLower().StartsWith("/c"))
            {
                SettingsDialog dialog = new SettingsDialog(settings);
                dialog.ShowDialog(); // We don't bother with a result, as settings are changed dynamically.
                // End here, even if a window the Advanced button opened (and hid) is still around
                Current.Shutdown();
            }
        }

    }
}
