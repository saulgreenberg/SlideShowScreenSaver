using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Application = System.Windows.Application;
using Image = System.Windows.Controls.Image;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Path = System.IO.Path;
// ReSharper disable ConditionalAccessQualifierIsNonNullableAccordingToAPIContract

namespace SlideShowScreenSaver
{
    public partial class MainWindow
    {
        public static MainWindow? MainWindowAccess;

        public readonly Settings Settings;

        private readonly DispatcherTimer TimerChangeSlide;
        private readonly DispatcherTimer TimerResumeAfterPause;

        // The mouse cursor is hidden while the slide show runs. Moving the mouse shows it,
        // and it is hidden again after this many seconds without movement.
        private const int HideCursorAfterSeconds = 7;
        private readonly DispatcherTimer TimerHideCursor;
        private System.Drawing.Point LastCursorPosition;

        private readonly bool IsPreviewMode;
        private readonly bool IsTuneMode;   // hosted by the Advanced (tuning) window

        // Confirm exit: with the setting on, the first non-shortcut key or mouse press beeps and shows a notice;
        // pressing any non-shortcut key or mouse button again within ExitConfirmSeconds exits.
        private const int ExitConfirmSeconds = 4;
        private readonly bool ConfirmExit;
        private readonly DispatcherTimer TimerExitConfirm;
        private bool ExitIsPending;
        private static SoundPlayer? ExitBeep;

        // Help (? or H key): what the slide show does and its shortcut keys, shown for this long or until a key is
        // pressed, then faded out over HelpFadeSeconds. The slide show is held while it shows.
        private const int HelpSeconds = 10;
        private const double HelpFadeSeconds = 0.75;
        private readonly DispatcherTimer TimerHideHelp;
        private bool _helpShowing;      // shown and not yet fading out
        private bool _pausedForHelp;    // the help paused a playing slide show, so hiding it resumes the show

        private string? CurrentSlidePath;

        private static readonly string[] TransitionEffects = new[] { "Fade" };
        private readonly int TransitionEffectIndex = 0;
        private readonly string TransitionType;

        private List<string> MediaPathsList = new();

        // The media list saved by the last completed scan, so the next slide show can start straight away.
        // Its first line is the folder that was scanned; the remaining lines are the files found.
        private static readonly string MediaListCachePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SlideShowScreenSaver", "MediaList.txt");

        private readonly List<string> HistoryList = new();
        private readonly int MaxHistoryItems = 50;
        private int HistoryIndex = -1;

        // Folder mode (toggled by M): slides are picked from the current slide's folder instead of the whole set.
        // The queue holds that folder's not-yet-shown files in random order; when it runs out, or M is pressed
        // again, random play over the whole set resumes.
        private Queue<string>? FolderModeQueue;
        private string? FolderModeFolder;
        private bool IsFolderMode => this.FolderModeQueue != null;

        // Ken Burns effect (setting): how far a photo zooms, and how long beyond the slide time it keeps moving,
        // so it is still moving while it fades out
        private bool KenBurns;   // toggled by K
        private const double KenBurnsZoom = 1.15;
        private const double KenBurnsExtraSeconds = 1.5;
        // Each image's running zoom and pan clocks, kept so pausing the slide show can freeze the motion
        private readonly Dictionary<Image, AnimationClock[]> KenBurnsClocks = new();

        // Mirrored edges (setting). Behind each photo, bottom to top: blur levels from heaviest to lightest,
        // then the sharp reflection, then a black shade. Each layer above the heaviest blur fades out with distance from
        // the photo, revealing the more blurred one below, so the blur increases the further from the photo.
        // Distances are fractions of the screen's smaller side.
        private bool MirroredBlurSetting;   // the style settings: mirrored edges, else zoom blur, else the plain blurred copy;
        private bool ChooseByAspectSetting; // or, with choose by aspect, zoom blur or mirrored edges chosen for each photo
        private bool StretchEdgesSetting;   // stretched edges (overrides mirrored edges and zoom blur)

        // Stretched edges (setting): the photo's edge pixels stretched out to the screen's edge, blurred more the
        // further out (blur radius = StretchBlurGrowth x StretchBlurStrength x distance), fading to grey (or black)
        internal static byte StretchFadeGreyLevel = 38;
        internal static double StretchBlurStrength = 1;
        internal static double StretchBlurGrowth = 0.69;
        private const int StretchSteps = 96;   // the computed strips' length in pixels, stretched over the space
        private Grid[] StretchLayers = Array.Empty<Grid>();
        private Image[] StretchNears = Array.Empty<Image>();   // the strip before the photo (left or top)
        private Image[] StretchFars = Array.Empty<Image>();    // the strip after it (right or bottom)

        // The background style of each photo slot (Image1, Image2). Usually the same for both, but with choose by aspect
        // it's decided per photo, so the outgoing and incoming slides of a fade can differ.
        private enum BackgroundStyle { None, Copy, Zoom, Mirror, Stretch }
        private readonly BackgroundStyle[] SlotStyles = { BackgroundStyle.None, BackgroundStyle.None };
        private bool BlurredBackgroundOn;
        private readonly Grid[] MirrorLayers;
        private readonly Border[] BlurBacks;
        private readonly Image[] BlurImages;
        private readonly MirrorLayerSet?[] MirrorLayerSets = new MirrorLayerSet?[2];
        private const double MirrorOverhang = 80;          // how far the layers extend past each screen edge, so blurs' soft edges are off screen

        // The background's look. These can be adjusted live in the tuning window (/tune); its "Copy values" button
        // gives the values to paste here to make them the defaults.
        internal static double MirrorSharpFraction = 0.08;   // the sharp reflection has faded out by here
        internal static double MirrorShadeFraction = 0.30;   // without fade to grey: the reflections darken gradually up to here...
        internal static double MirrorShadeMax = 0.45;        // ...to this darkness (0 = not at all, 1 = black)

        // Fade to grey (setting, with either blurred background): a stronger blur, and the empty space fades from the
        // photo's edge to solid dark grey at the screen's edge. In mirrored mode the sharp reflection and blur levels
        // give way this many times sooner; the plain blurred copy uses a larger blur radius.
        private bool FadeToGrey;
        private readonly System.Windows.Shapes.Rectangle[] BlurShades;
        private readonly System.Windows.Media.Effects.BlurEffect[] PlainBlurEffects;
        internal static byte FadeGreyLevel = 0x26;              // the grey's brightness (0 = black, 255 = white)
        internal static double FadeGreyStart = 0;               // where the grey starts, as a fraction of the way from the photo's edge to the screen's
        internal static double FadeToGreyMirrorSpeedUp = 2;
        internal static double PlainBlurRadius = 60;
        internal static double PlainBlurRadiusFadeToGrey = 100;
        internal static double PlainBlurOpacity = 0.55;         // the plain blurred copy's brightness (over black)
        // The blurred copy's blur strength: its blur radius is multiplied by it (zoom blur and mirrored edges have their own)
        internal static double BlurStrength = 1;

        // Zoom blur (setting, a blurred background style): a copy of the photo scaled to cover the screen, zoomed in a
        // little more (so the blur's soft edges are off screen), heavily blurred and darkened, with a drop shadow under the
        // sharp photo. Shown only when the photo's shape differs enough from the screen's to leave noticeable space.
        private bool ZoomBlurSetting;
        internal static double ZoomBrightness = 0.624;          // the blurred copy's brightness (1 = as bright as the photo)
        internal static double ZoomBlurWidthFraction = 0.05;  // blur radius, as a fraction of the screen's width (5%)
        internal static double ZoomScale = 1.15;               // extra zoom beyond covering the screen
        internal static double ZoomShadowOpacity = 0;          // drop shadow under the photo: darkness (0 = none, the default, as it works against the edge blend)...
        internal static double ZoomShadowBlur = 32;            // ...softness...
        internal static double ZoomShadowDepth = 12;           // ...and how far down it falls
        internal static double ZoomMinShapeDifference = 0.15;  // shown only if the photo's shape differs from the screen's by more than this
        internal static double ZoomEdgeBlend = 29.604;             // edge blend: how far beyond the photo's edge it reaches (0 = none)...
        internal static double ZoomEdgeBlendBlur = 0.831;       // ...and its blur radius, as a fraction of that distance
        private System.Windows.Shapes.Rectangle[] EdgeBlends = Array.Empty<System.Windows.Shapes.Rectangle>();
        internal static byte ZoomFadeGreyLevel = 83;           // zoom blur's own grey for fade to grey (the other styles use FadeGreyLevel)
        internal static double ZoomBlurStrength = 0.619;       // zoom blur's own blur strength (the other styles use BlurStrength)
        private const double ZoomSourceSize = 200;             // the blurred copy is made from a copy this many pixels across (cheaper, looks the same)
        private static Color FadeGreyColour => Color.FromRgb(FadeGreyLevel, FadeGreyLevel, FadeGreyLevel);
        private static Color ZoomFadeGreyColour => Color.FromRgb(ZoomFadeGreyLevel, ZoomFadeGreyLevel, ZoomFadeGreyLevel);
        private static Color MirrorFadeGreyColour => Color.FromRgb(MirrorFadeGreyLevel, MirrorFadeGreyLevel, MirrorFadeGreyLevel);

        // Mirrored edges' own grey (for fade to grey) and blur strength (the blurred copy uses FadeGreyLevel and BlurStrength)
        internal static byte MirrorFadeGreyLevel = 26;
        internal static double MirrorBlurStrength = 2.24;

        // Blur levels, lightest first. Each starts from a shrunken copy of the photo (cheaply blurry when stretched back
        // up) and adds a moderate blur to smooth it. FadeOut: where the level has faded out, revealing the next one;
        // the last (heaviest) level never fades.
        internal static readonly (double Shrink, double BlurRadius, double FadeOut)[] MirrorBlurLevels =
        {
            (1 / 4.0,  10, 0.25),
            (1 / 16.0, 20, 0.50),
            (1 / 48.0, 30, double.PositiveInfinity)
        };

        // The layers behind one photo
        private sealed class MirrorLayerSet
        {
            public required System.Windows.Shapes.Rectangle[] Blurred;   // lightest first, as MirrorBlurLevels
            public required System.Windows.Shapes.Rectangle Sharp;
            public required System.Windows.Shapes.Rectangle Shade;
        }

        // Cross-fade length when stepping with the arrow keys (timed slide changes use 0.75 s)
        private const double ArrowFadeSeconds = 0.25;

        private readonly Image[] ImageControls;
        private int CurrentCtrlIndex;

        private readonly Random Random = new();

        private static int resumePauseDuration = 60;
        private static int pauseCountDown = 60;

        // Video state
        private bool _videoIsActive;
        private bool _isClosing;
        private bool _isPaused;
        private DispatcherTimer? _clipTimer;

        private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".mkv", ".mov", ".avi", ".wmv", ".m4v", ".webm"
        };

        private static bool IsVideoFile(string path) =>
            VideoExtensions.Contains(Path.GetExtension(path));

        // Photos are decoded by Windows (WIC). HEIC/HEIF needs Microsoft's HEIF Image Extension (and HEVC Video
        // Extension), standard on most Windows 11 PCs; where it's missing, those files are skipped (see ShowSlide).
        internal static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".heic", ".heif"
        };

        private static bool IsHeifFile(string path) =>
            Path.GetExtension(path).Equals(".heic", StringComparison.OrdinalIgnoreCase) ||
            Path.GetExtension(path).Equals(".heif", StringComparison.OrdinalIgnoreCase);

        // tunePhoto: for the tuning window (/tune), which hosts this window's content: show just this photo, still,
        // with no keys, timer or cursor handling (as in preview mode)
        public MainWindow(Settings settings, bool isPreviewMode, string? tunePhoto = null)
        {
            InitializeComponent();
            this.Settings = settings;
            this.IsPreviewMode = isPreviewMode || tunePhoto != null;
            this.IsTuneMode = tunePhoto != null;
            MainWindow.MainWindowAccess = this;

            this.TransitionType = TransitionEffects[this.TransitionEffectIndex];
            this.ImageControls = new[] { Image1, Image2 };

            // Ken Burns effect: each image gets a zoom and a pan transform (about its centre) to animate.
            // Off when tuning, so the photo holds still for judging the background.
            this.KenBurns = this.Settings.KenBurns && tunePhoto == null;
            foreach (Image image in this.ImageControls)
            {
                var transforms = new TransformGroup();
                transforms.Children.Add(new ScaleTransform(1, 1));
                transforms.Children.Add(new TranslateTransform(0, 0));
                image.RenderTransformOrigin = new Point(0.5, 0.5);
                image.RenderTransform = transforms;
            }

            // Blurred background (toggled by B), in the chosen style; see SetBlurredBackground and StyleFor
            this.MirrorLayers = new[] { Mirror1, Mirror2 };
            this.BlurBacks = new[] { BlurBack1, BlurBack2 };
            this.BlurImages = new[] { BlurImage1, BlurImage2 };
            this.MirroredBlurSetting = this.Settings.MirroredBlur;
            this.ZoomBlurSetting = this.Settings.ZoomBlur;
            this.ChooseByAspectSetting = this.Settings.ChooseByAspect;
            this.StretchEdgesSetting = this.Settings.StretchEdges;
            this.StretchLayers = new[] { Stretch1, Stretch2 };
            this.StretchNears = new[] { StretchNear1, StretchNear2 };
            this.StretchFars = new[] { StretchFar1, StretchFar2 };
            this.EdgeBlends = new[] { EdgeBlend1, EdgeBlend2 };
            this.BlurShades = new[] { BlurShade1, BlurShade2 };
            this.PlainBlurEffects = new[] { BlurEffect1, BlurEffect2 };
            this.FadeToGrey = this.Settings.FadeToGrey;
            SetBlurredBackground(this.Settings.BlurredBackground);
            // Recompute where the photos sit, for the backgrounds, when the screen area's size is known or changes
            this.RootContainer.SizeChanged += (_, _) =>
            {
                for (int i = 0; i < this.ImageControls.Length; i++)
                    RefreshBackground(i);
            };

            // Wire up the video player
            VideoPlayer.ControlsVisible         = false;   // screensaver defaults: AutoPlay=true, AutoRepeat=false
            VideoPlayer.FadeEffectBetweenVideos = true;
            VideoPlayer.IsMuted                 = true;    // muted during autoplay; unmuted only when paused
            VideoPlayer.MediaEnded             += VideoPlayer_MediaEnded;
            VideoPlayer.MediaFailed            += VideoPlayer_MediaFailed;
            VideoPlayer.PlayPauseClicked       += VideoPlayer_PlayPauseClicked;

            this.TimerChangeSlide = new DispatcherTimer
            {
                Interval = new TimeSpan(0, 0, this.Settings.Timing)
            };
            this.TimerChangeSlide.Tick += TimerChangeSlide_Tick;

            this.TimerResumeAfterPause = new DispatcherTimer
            {
                Interval = new TimeSpan(0, 0, 2)
            };
            this.TimerResumeAfterPause.Tick += TimerResumeAfterPause_Tick;

            this.TimerHideCursor = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(HideCursorAfterSeconds)
            };
            this.TimerHideCursor.Tick += (_, _) => HideCursor();

            this.ConfirmExit = this.Settings.ConfirmExit;
            this.TimerExitConfirm = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(ExitConfirmSeconds)
            };
            this.TimerExitConfirm.Tick += (_, _) => CancelPendingExit();

            this.TimerHideHelp = new DispatcherTimer { Interval = TimeSpan.FromSeconds(HelpSeconds) };
            this.TimerHideHelp.Tick += (_, _) => HideHelp();
            // Using the video controls (only reachable when paused on a video) cancels a pending exit.
            // Preview, as the controls may mark the click handled before it bubbles up.
            VideoPlayer.PreviewMouseDown += (_, _) => CancelPendingExit();

            if (tunePhoto != null)
            {
                this.DisplayText.Visibility = Visibility.Collapsed;
                TuneShowPhoto(tunePhoto);
            }
            else if (this.IsPreviewMode)
            {
                // Preview pane: image-only set, loaded synchronously before showing.
                // Use the list saved by the last full scan if there is one, as scanning a large folder is slow.
                List<string> cachedList = ReadMediaListCache(this.Settings.PhotoFolder);
                this.MediaPathsList = (cachedList.Count > 0 ? cachedList : LoadMediaFolders(this.Settings.PhotoFolders))
                    .Where(p => !IsVideoFile(p)).ToList();
                this.DisplayText.FontSize = 8.0;
                this.DisplayText.StrokeThickness = .2;
                this.DisplayText.Margin = new Thickness(0);
                this.InitializeSlideShow();
            }
            else
            {
                this.DisplayText.FontSize = this.Settings.DisplayFontSize;
                this.DisplayText.StrokeThickness = this.DisplayText.FontSize / 26.0;
                this.ExitNoticeText.FontSize = this.Settings.DisplayFontSize;
                this.LastCursorPosition = System.Windows.Forms.Cursor.Position;
                HideCursor();
                // Hide it again once the window is on screen: until then, Windows keeps showing the
                // previous cursor until the mouse moves, and that move would then show it
                this.ContentRendered += (_, _) => HideCursor();
            }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (this.IsPreviewMode) return;  // constructor already loaded and initialized

            // The saved media list is labelled with the whole folder setting, so it is only reused for the same folders
            string folderSetting = this.Settings.PhotoFolder;
            string[] folders = this.Settings.PhotoFolders;
            bool includeVideos = this.Settings.IncludeVideos;

            // Folders that no longer exist are skipped; stop only if none of them exist
            if (!folders.Any(Directory.Exists))
            {
                this.DisplayText.Text = folders.Length == 1
                    ? "The specified folder does not exist: " + folders[0]
                    : "None of the specified folders exist: " + string.Join(", ", folders);
                return;
            }

            this.DisplayText.Text = "Loading media…";

            // Start straight away from the list saved by the last scan of these folders, if there is one.
            // Files deleted since then are skipped when picked (see PickRandomExistingSlide).
            List<string> cachedList = (await Task.Run(() => ReadMediaListCache(folderSetting)))
                .Where(f => includeVideos || !IsVideoFile(f))
                .ToList();
            bool startedFromCache = cachedList.Count > 0;
            if (startedFromCache)
            {
                this.MediaPathsList = cachedList;
                this.InitializeSlideShow();
            }

            // Scan the folder in the background, save the result for next time, and then use it,
            // so files added since the last scan are included
            List<string> scannedList;
            try
            {
                scannedList = await Task.Run(() =>
                {
                    List<string> list = LoadMediaFolders(folders).ToList();
                    WriteMediaListCache(folderSetting, list);
                    return list;
                });
            }
            catch (Exception ex)
            {
                // Keep showing the saved list if the scan fails
                if (!startedFromCache)
                    this.DisplayText.Text = ex.Message;
                return;
            }

            // This runs on the UI thread, so replacing the list can't clash with picking a slide from it
            this.MediaPathsList = scannedList.Where(f => includeVideos || !IsVideoFile(f)).ToList();
            if (!startedFromCache)
                this.InitializeSlideShow();
        }

        internal static List<string> ReadMediaListCache(string folder)
        {
            try
            {
                if (!File.Exists(MediaListCachePath))
                    return new List<string>();
                string[] lines = File.ReadAllLines(MediaListCachePath);
                // Ignore a list saved for a different folder
                if (lines.Length == 0 || !string.Equals(lines[0], folder, StringComparison.OrdinalIgnoreCase))
                    return new List<string>();
                return lines.Skip(1).Where(l => l.Length > 0).ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        private static void WriteMediaListCache(string folder, List<string> mediaPaths)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MediaListCachePath)!);
                // Write to a temporary file first, so a screensaver closed mid-write can't leave a partial list
                string tempPath = MediaListCachePath + ".tmp";
                File.WriteAllLines(tempPath, new[] { folder }.Concat(mediaPaths));
                File.Move(tempPath, MediaListCachePath, true);
            }
            catch
            {
                // Not being able to save the list only means the next start waits for a full scan
            }
        }

        private void InitializeSlideShow()
        {
            if (!this.MediaPathsList.Any())
            {
                this.DisplayText.Text = "No images or videos found in: " + PhotoFoldersText();
                this.Stop();
            }
            else
            {
                this.Start();
            }
        }

        // All photos and videos in the given folders and their sub-folders. A folder inside another selected folder
        // is skipped, as the outer folder's scan already includes it, so no file appears twice.
        private IEnumerable<string> LoadMediaFolders(IEnumerable<string> folders)
        {
            List<string> existing = folders
                .Where(Directory.Exists)
                .Select(f => Path.GetFullPath(f).TrimEnd('\\'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            List<string> outermost = existing
                .Where(f => !existing.Any(other =>
                    other.Length < f.Length && f.StartsWith(other + "\\", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            return outermost.SelectMany(LoadMediaFolder);
        }

        // Text naming the photo folders, for messages
        private string PhotoFoldersText()
        {
            string[] folders = this.Settings.PhotoFolders;
            return folders.Length == 1 ? folders[0] : "the selected folders";
        }

        private IEnumerable<string> LoadMediaFolder(string path)
        {
            if (!Directory.Exists(path))
                return Enumerable.Empty<string>();

            return Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories)
                .Where(file => ImageExtensions.Contains(Path.GetExtension(file)) || IsVideoFile(file));
        }

        #region Slide show playing: Start / Stop / TogglePlay / Navigate

        private bool IsPlaying() => this.TimerChangeSlide?.IsEnabled == true;

        // Show video controls and disable the input-blocking overlay.
        // Called whenever _isPaused && _videoIsActive is true.
        private void ShowVideoControls()
        {
            VideoPlayer.ControlsFadeOutDuration = TimeSpan.FromHours(1);  // prevent auto-hide
            InputBlockingOverlay.Visibility = Visibility.Collapsed;
            DisplayTextLabel.IsHitTestVisible = false;
            VideoPlayer.ControlsVisible = true;
        }

        // Hide video controls and restore the input-blocking overlay.
        // Called when returning to normal (playing) video state.
        private void HideVideoControls()
        {
            VideoPlayer.ControlsFadeOutDuration = TimeSpan.FromSeconds(4);
            VideoPlayer.ControlsVisible = false;
            InputBlockingOverlay.Visibility = Visibility.Visible;
            DisplayTextLabel.IsHitTestVisible = true;
        }

        // Resume from a Space-bar pause.
        // Video: resumes the current video and restarts the clip timer.
        // Image: advances immediately to the next slide (the next one in the history if the arrow keys went back).
        private void Start()
        {
            _isPaused = false;
            pauseCountDown = resumePauseDuration;
            TimerResumeAfterPause.Stop();
            VideoPlayer.IsMuted = true;
            SetKenBurnsPaused(false);
            if (_videoIsActive)
            {
                HideVideoControls();
                _ = VideoPlayer.Play();
                StartClipTimer();
            }
            else
            {
                TimerChangeSlide.Start();
                ShowSlide();
            }
        }

        // Pause the slideshow (Space bar pressed).
        // Pauses the current video and shows its controls if a video is active.
        private void Stop()
        {
            _isPaused = true;
            pauseCountDown = resumePauseDuration;
            TimerChangeSlide.Stop();
            TimerResumeAfterPause.Start();
            StopClipTimer();
            VideoPlayer.IsMuted = false;
            SetKenBurnsPaused(true);
            if (_videoIsActive)
            {
                _ = VideoPlayer.Pause();
                ShowVideoControls();
            }
        }

        private void TogglePlay()
        {
            if (_isPaused)
                Start();
            else
                Stop();
        }

        private void Navigate(DirectionEnum direction)
        {
            bool wasPlaying = IsPlaying();
            TimerChangeSlide.Stop();
            TimerResumeAfterPause.Stop();
            pauseCountDown = resumePauseDuration;
            ShowSlide(true, direction);
            if (wasPlaying)
                TimerChangeSlide.Start();
            // Restart the auto-resume countdown after each navigation while paused.
            if (_isPaused)
                TimerResumeAfterPause.Start();
        }

        // End or E pressed: jump to the newest slide in the history (where the show had got to before the arrow keys went back).
        // Does nothing if that slide is already showing.
        private void GoToNewestSlide()
        {
            int newestIndex = this.HistoryList.Count - 1;
            if (this.HistoryIndex >= newestIndex) return;
            // Step to it as → would from the slide just before it, with the same timer handling and quick fade
            this.HistoryIndex = newestIndex - 1;
            Navigate(DirectionEnum.Next);
        }

        public void ShowSlide() => ShowSlide(false, DirectionEnum.None);

        public void ShowSlide(bool fromHistoryList, DirectionEnum direction)
        {
            StopClipTimer();

            if (!this.MediaPathsList.Any())
            {
                this.DisplayText.Text = "No images or videos found in: " + PhotoFoldersText();
                this.Stop();
                return;
            }

            try
            {
                int oldCtrlIndex = this.CurrentCtrlIndex;
                // Arrow keys: a quicker cross-fade, so stepping through slides feels responsive
                double fadeSpeed = direction == DirectionEnum.None ? 1 : 0.75 / ArrowFadeSeconds;
                int historyListCount = this.HistoryList.Count;

                this.CurrentCtrlIndex = (this.CurrentCtrlIndex + 1) % 2;
                Image imgOld = this.ImageControls[oldCtrlIndex];
                Image imgNew = this.ImageControls[this.CurrentCtrlIndex];

                // Navigate history to determine CurrentSlidePath
                if (fromHistoryList && direction == DirectionEnum.Next)
                {
                    if (this.HistoryIndex + 1 >= this.HistoryList.Count)
                        fromHistoryList = false;
                    else
                        this.HistoryIndex++;
                }
                else if (fromHistoryList && direction == DirectionEnum.Previous)
                {
                    if (this.HistoryIndex > 0)
                        this.HistoryIndex--;
                }
                else if (!fromHistoryList && !this.IsFolderMode && this.HistoryIndex + 1 < historyListCount)
                {
                    // The show moved on by itself (timer, resume, video end) while back in the history after the arrow keys:
                    // continue forward through the slides already seen, so none is skipped and ← still shows the slide before.
                    // In folder mode the folder's next file is shown instead, as M asked for that folder.
                    this.HistoryIndex++;
                    fromHistoryList = true;
                }

                if (fromHistoryList && this.HistoryIndex < historyListCount)
                {
                    if (this.HistoryIndex < 0 || this.HistoryIndex >= historyListCount)
                        return;
                    this.CurrentSlidePath = this.HistoryList[this.HistoryIndex];
                }
                else
                {
                    string? slidePath = PickNextFolderModeSlide() ?? PickRandomExistingSlide();
                    if (slidePath == null)
                    {
                        this.DisplayText.Text = "No images or videos found in: " + PhotoFoldersText();
                        this.Stop();
                        return;
                    }
                    this.CurrentSlidePath = slidePath;
                    this.HistoryList.Add(this.CurrentSlidePath);
                    if (this.HistoryList.Count > this.MaxHistoryItems)
                        this.HistoryList.RemoveAt(0);
                    // The new slide is at the end of the history (in folder mode, the marker may have been further back)
                    this.HistoryIndex = this.HistoryList.Count - 1;
                }

                if (IsVideoFile(this.CurrentSlidePath))
                {
                    this.DisplayText.Text = DisplayTextBasedOnSettings(this.Settings, this.CurrentSlidePath, !_isPaused);
                    ShowVideoSlide(this.CurrentSlidePath, imgOld);
                }
                else
                {
                    ImageSource newSource;
                    try
                    {
                        newSource = CreateImageSource(this.CurrentSlidePath, true);
                    }
                    catch (Exception ex)
                    {
                        // Unreadable (damaged, or a HEIC file without the HEIF codec): skip it rather than show an error
                        this.CurrentCtrlIndex = oldCtrlIndex;
                        SkipUnreadableImage(this.CurrentSlidePath, ex);
                        return;
                    }
                    imgNew.Source = newSource;
                    RefreshBackground(this.CurrentCtrlIndex);
                    StartKenBurns(imgNew);

                    if (_videoIsActive)
                    {
                        // Video → Image: reset all video control state, then cross-dissolve.
                        _videoIsActive = false;
                        VideoPlayer.ControlsFadeOutDuration = TimeSpan.FromSeconds(4);
                        VideoPlayer.ControlsVisible = false;
                        DisplayTextLabel.IsHitTestVisible = true;
                        imgNew.Opacity = 0;
                        imgNew.Visibility = Visibility.Visible;

                        this.DisplayText.Text = DisplayTextBasedOnSettings(this.Settings, this.CurrentSlidePath, !_isPaused);

                        var duration = new Duration(TimeSpan.FromSeconds(0.75 / fadeSpeed));
                        var fadeIn  = new DoubleAnimation(0, 1, duration);
                        var fadeOut = new DoubleAnimation(1, 0, duration);

                        fadeOut.Completed += (s, e) =>
                        {
                            if (_videoIsActive) return;
                            VideoPlayer.BeginAnimation(UIElement.OpacityProperty, null);
                            VideoPlayer.Opacity = 1;
                            VideoPlayer.Visibility = Visibility.Collapsed;
                            InputBlockingOverlay.Visibility = Visibility.Collapsed;
                            _ = VideoPlayer.Stop();
                            if (!_isPaused)
                                TimerChangeSlide.Start();
                        };

                        imgNew.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                        VideoPlayer.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                    }
                    else
                    {
                        // Image → Image: storyboard cross-dissolve.
                        // imgNew may be Collapsed if a prior image→video transition collapsed both
                        // images; make it Visible so the FadeIn storyboard is actually rendered.
                        this.DisplayText.Text = DisplayTextBasedOnSettings(this.Settings, this.CurrentSlidePath, !_isPaused);
                        imgNew.Visibility = Visibility.Visible;

                        Storyboard? StboardFadeOut = (Resources[$"{TransitionType}Out"] as Storyboard)?.Clone();
                        Storyboard? StboardFadeIn  = (Resources[$"{TransitionType}In"]  as Storyboard)?.Clone();
                        if (StboardFadeOut != null) StboardFadeOut.SpeedRatio = fadeSpeed;
                        if (StboardFadeIn != null) StboardFadeIn.SpeedRatio = fadeSpeed;
                        StboardFadeOut?.Begin(imgOld);
                        StboardFadeIn?.Begin(imgNew);
                    }
                }
            }
            catch (Exception ex)
            {
                this.DisplayText.Text = ex.Message;
            }
        }

        // Drops an image that couldn't be decoded from the slide show, then shows another slide instead.
        // If it's a HEIC/HEIF file that Windows has no decoder for, all HEIC/HEIF files are dropped, as none can be shown.
        // The next slide is shown via the dispatcher rather than by calling ShowSlide directly, so many unreadable
        // files in a row can't build up a deep call stack.
        private void SkipUnreadableImage(string path, Exception ex)
        {
            Func<string, bool> drop = IsHeifFile(path) && ex is NotSupportedException
                ? IsHeifFile
                : p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase);

            this.MediaPathsList.RemoveAll(p => drop(p));
            if (this.FolderModeQueue != null)
                this.FolderModeQueue = new Queue<string>(this.FolderModeQueue.Where(p => !drop(p)));
            this.HistoryList.RemoveAll(p => drop(p));
            this.HistoryIndex = this.HistoryList.Count - 1;

            this.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(ShowSlide));
        }

        // The list may come from an earlier scan, so a file picked from it may since have been deleted or moved.
        // Such files are dropped from the list and another is picked, until one that exists is found.
        // Returns null if none of the files exist.
        private string? PickRandomExistingSlide()
        {
            while (this.MediaPathsList.Count > 0)
            {
                int index = Random.Next(0, this.MediaPathsList.Count);
                string candidate = this.MediaPathsList[index];
                if (File.Exists(candidate))
                    return candidate;
                this.MediaPathsList.RemoveAt(index);
            }
            return null;
        }

        // Turns the blurred background on or off (at startup from the setting, and by B), setting up each photo slot
        // with its style
        private void SetBlurredBackground(bool on)
        {
            this.BlurredBackgroundOn = on;
            for (int i = 0; i < this.ImageControls.Length; i++)
                ConfigureSlot(i, StyleFor(i));
        }

        // The background style photo slot [index] should have: none when the blurred background is off; otherwise the
        // chosen style, or with choose by aspect, the one suiting this photo on this screen
        private BackgroundStyle StyleFor(int index)
        {
            if (!this.BlurredBackgroundOn) return BackgroundStyle.None;
            if (!this.ChooseByAspectSetting)
            {
                return this.StretchEdgesSetting ? BackgroundStyle.Stretch
                     : this.MirroredBlurSetting ? BackgroundStyle.Mirror
                     : this.ZoomBlurSetting ? BackgroundStyle.Zoom
                     : BackgroundStyle.Copy;
            }

            // Choose by aspect. On a landscape screen: a landscape photo with space at its sides (narrower than the
            // screen) gets mirrored edges; a portrait photo, or a landscape photo with space above and below (wider than
            // the screen), gets zoom blur. On a portrait screen, the same turned sideways.
            double width = this.RootContainer.ActualWidth;
            double height = this.RootContainer.ActualHeight;
            if (this.ImageControls[index].Source is not ImageSource source || source.Width <= 0 || source.Height <= 0 ||
                width <= 0 || height <= 0)
                return BackgroundStyle.Zoom;   // not known yet; RefreshBackground decides again once it is
            bool screenLandscape = width >= height;
            bool photoLandscape = source.Width >= source.Height;
            bool spaceAtSides = source.Width / source.Height < width / height;
            bool mirror = screenLandscape ? photoLandscape && spaceAtSides : !photoLandscape && !spaceAtSides;
            return mirror ? BackgroundStyle.Mirror : BackgroundStyle.Zoom;
        }

        // For a newly shown photo, or a new screen size: re-chooses the slot's style if it should change (choose by
        // aspect), then fits its layers to the photo
        private void RefreshBackground(int index)
        {
            BackgroundStyle style = StyleFor(index);
            if (style != this.SlotStyles[index])
                ConfigureSlot(index, style);
            else
                UpdateBackground(index);
        }

        // Sets up photo slot [index]'s background layers for a style: first removing every style's layers and settings,
        // then adding this style's
        private void ConfigureSlot(int index, BackgroundStyle style)
        {
            this.SlotStyles[index] = style;
            Image photo = this.ImageControls[index];
            Grid mirror = this.MirrorLayers[index];
            Border blurBack = this.BlurBacks[index];

            // Remove both kinds of background. Clearing a binding returns the property to its default
            // (Visible), so hide the layers explicitly.
            BindingOperations.ClearAllBindings(mirror);
            mirror.Visibility = Visibility.Collapsed;
            BindingOperations.ClearAllBindings(blurBack);
            BindingOperations.ClearBinding(this.BlurImages[index], Image.SourceProperty);
            blurBack.Visibility = Visibility.Collapsed;
            blurBack.CacheMode = null;
            this.BlurImages[index].Source = null;
            this.BlurImages[index].Visibility = Visibility.Visible;
            photo.ClearValue(UIElement.OpacityMaskProperty);
            photo.Effect = null;
            photo.CacheMode = null;
            System.Windows.Shapes.Rectangle edgeBlend = this.EdgeBlends[index];
            BindingOperations.ClearAllBindings(edgeBlend);
            edgeBlend.Visibility = Visibility.Collapsed;
            edgeBlend.Fill = null;
            edgeBlend.CacheMode = null;
            Grid stretch = this.StretchLayers[index];
            BindingOperations.ClearAllBindings(stretch);
            stretch.Visibility = Visibility.Collapsed;
            this.StretchNears[index].Source = null;
            this.StretchFars[index].Source = null;

            // The plain blurred copy's look (zoom blur sets its own in UpdateZoomBlur)
            this.PlainBlurEffects[index].Radius = (this.FadeToGrey ? PlainBlurRadiusFadeToGrey : PlainBlurRadius) * BlurStrength;
            this.BlurImages[index].Opacity = PlainBlurOpacity;
            if (this.BlurImages[index].RenderTransform is ScaleTransform blurZoom)
                blurZoom.ScaleX = blurZoom.ScaleY = 1.15;

            if (style == BackgroundStyle.Mirror)
            {
                this.MirrorLayerSets[index] ??= BuildMirrorLayers(mirror);
                // The mirror's sharp layer already draws the photo itself (unmirrored, fully shown over the photo's
                // area), so the photo control is made to draw nothing. Each slide is then one picture, photo plus
                // reflections, fading as a unit; with the photo drawn on top, the old photo's edges showed as lines
                // across the new slide during a cross-fade. The photo control stays, as its opacity, visibility and
                // transform still drive the mirror.
                photo.OpacityMask = Brushes.Transparent;
                SetMirrorCache(mirror);
                mirror.SetBinding(UIElement.OpacityProperty, new Binding(nameof(UIElement.Opacity)) { Source = photo });
                mirror.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = photo });
                // Same zoom and pan as the photo (both fill the screen and zoom about its centre), so the
                // reflections stay aligned with its edges while it moves
                mirror.RenderTransform = photo.RenderTransform;
            }
            else if (style == BackgroundStyle.Zoom)
            {
                // The blurred copy is set (from a small copy of the photo) in UpdateZoomBlur, so only its fading
                // and visibility follow the photo
                blurBack.SetBinding(UIElement.OpacityProperty, new Binding(nameof(UIElement.Opacity)) { Source = photo });
                blurBack.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = photo });
                // The blurred background is a finished, pre-blurred picture (see RenderZoomBackground), so it needs
                // no cache. Draw the photo, with any drop shadow, once into a cached picture, so fades don't re-run
                // the shadow every frame (with Ken Burns, at its zoom, to stay sharp).
                photo.CacheMode = new BitmapCache
                {
                    RenderAtScale = this.KenBurns ? KenBurnsZoom : 1,
                    EnableClearType = false,
                    SnapsToDevicePixels = false
                };
                // The edge blend fades, hides and moves with the photo; cached like it (its blur runs once)
                edgeBlend.SetBinding(UIElement.OpacityProperty, new Binding(nameof(UIElement.Opacity)) { Source = photo });
                edgeBlend.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = photo });
                edgeBlend.RenderTransform = photo.RenderTransform;
                edgeBlend.CacheMode = new BitmapCache
                {
                    RenderAtScale = this.KenBurns ? KenBurnsZoom : 1,
                    EnableClearType = false,
                    SnapsToDevicePixels = false
                };
            }
            else if (style == BackgroundStyle.Copy)
            {
                // The blurred copy is a finished picture (made in UpdateBlurCopy), so only its fading and visibility
                // follow the photo
                blurBack.SetBinding(UIElement.OpacityProperty, new Binding(nameof(UIElement.Opacity)) { Source = photo });
                blurBack.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = photo });
            }
            else if (style == BackgroundStyle.Stretch)
            {
                // The strips (computed in UpdateStretch) fade, hide and move with the photo
                stretch.SetBinding(UIElement.OpacityProperty, new Binding(nameof(UIElement.Opacity)) { Source = photo });
                stretch.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(UIElement.Visibility)) { Source = photo });
                stretch.RenderTransform = photo.RenderTransform;
            }
            UpdateBackground(index);
        }

        // Tuning window: show this photo, still (no slide timer)
        internal void TuneShowPhoto(string path)
        {
            this.MediaPathsList = new List<string> { path };
            this.HistoryList.Clear();
            this.HistoryIndex = -1;
            this.TimerChangeSlide.Stop();
            ShowSlide();
        }

        // Tuning window: the style of the photo showing ("Copy", "Zoom", "Mirror" or "None")
        internal string TuneCurrentStyle => this.SlotStyles[this.CurrentCtrlIndex].ToString();

        // Tuning window: redraw the background with these options and the current tuning values
        internal void TuneApply(bool blurredBackground, bool mirrored, bool zoom, bool chooseByAspect, bool stretch, bool fadeToGrey)
        {
            this.StretchEdgesSetting = stretch;
            this.MirroredBlurSetting = mirrored;
            this.ZoomBlurSetting = zoom;
            this.ChooseByAspectSetting = chooseByAspect;
            this.FadeToGrey = fadeToGrey;
            SetBlurredBackground(blurredBackground);
        }

        // Fits the photo's layers to where photo [index] sits on screen: the mirror layers, or the plain blur's grey fade
        private void UpdateBackground(int index)
        {
            UpdateMirror(index);
            UpdateZoomBlur(index);
            UpdateBlurCopy(index);
            UpdateStretch(index);
            UpdateBlurShade(index);
        }

        // Stretched edges: computes and places the strips on the two sides of photo [index] that have space (left and
        // right, or top and bottom), each the photo's edge pixels stretched out to the screen's edge
        private void UpdateStretch(int index)
        {
            if (this.SlotStyles[index] != BackgroundStyle.Stretch) return;
            Image near = this.StretchNears[index];
            Image far = this.StretchFars[index];
            double width = this.RootContainer.ActualWidth;
            double height = this.RootContainer.ActualHeight;
            if (this.ImageControls[index].Source is not BitmapSource source || source.PixelWidth <= 0 || source.PixelHeight <= 0 ||
                width <= 0 || height <= 0)
                return;   // no photo yet, or not laid out yet; SizeChanged calls this again

            Rect photo = PhotoRectOnScreen(source, width, height);
            bool spaceAtSides = photo.Width < width - 1;
            double gap = spaceAtSides ? photo.Left : photo.Top;
            if (gap < 1)
            {
                near.Source = far.Source = null;   // the photo fills the screen
                return;
            }
            const double overlap = 2;   // tucked under the photo, so no hairline shows between them
            Color target = this.FadeToGrey ? Color.FromRgb(StretchFadeGreyLevel, StretchFadeGreyLevel, StretchFadeGreyLevel) : Colors.Black;
            double photoLength = spaceAtSides ? photo.Height : photo.Width;
            near.Source = MakeStretchStrip(source, spaceAtSides, nearSide: true, gap, photoLength, target);
            far.Source = MakeStretchStrip(source, spaceAtSides, nearSide: false, gap, photoLength, target);
            if (spaceAtSides)
            {
                near.Width = far.Width = gap + overlap;
                near.Height = far.Height = photo.Height;
                near.Margin = new Thickness(0, photo.Top, 0, 0);
                far.Margin = new Thickness(photo.Right - overlap, photo.Top, 0, 0);
            }
            else
            {
                near.Width = far.Width = photo.Width;
                near.Height = far.Height = gap + overlap;
                near.Margin = new Thickness(photo.Left, 0, 0, 0);
                far.Margin = new Thickness(photo.Left, photo.Bottom - overlap, 0, 0);
            }
        }

        // One stretched strip: takes the photo's edge line (averaging the outermost 3 pixels), and for each of
        // StretchSteps distances from the photo out to the screen's edge, blurs that line (more the further out) and
        // fades it toward the target colour. The result is StretchSteps pixels across (from the photo outward), and
        // as long as the photo's edge; stretched into place, each pixel row extends the photo's edge pixel straight out.
        private static BitmapSource MakeStretchStrip(BitmapSource source, bool sides, bool nearSide, double gap,
            double photoLength, Color target)
        {
            // The edge line, as BGRA bytes
            var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int length = sides ? bgra.PixelHeight : bgra.PixelWidth;
            const int depth = 3;
            int across = Math.Min(depth, sides ? bgra.PixelWidth : bgra.PixelHeight);
            var rect = sides
                ? new Int32Rect(nearSide ? 0 : bgra.PixelWidth - across, 0, across, length)
                : new Int32Rect(0, nearSide ? 0 : bgra.PixelHeight - across, length, across);
            int stride = rect.Width * 4;
            var pixels = new byte[stride * rect.Height];
            bgra.CopyPixels(rect, pixels, stride, 0);

            var line = new double[3][];   // B, G, R along the edge
            for (int c = 0; c < 3; c++) line[c] = new double[length];
            for (int i = 0; i < length; i++)
            {
                for (int a = 0; a < across; a++)
                {
                    int offset = sides ? i * stride + a * 4 : a * stride + i * 4;
                    for (int c = 0; c < 3; c++) line[c][i] += pixels[offset + c];
                }
                for (int c = 0; c < 3; c++) line[c][i] /= across;
            }

            // Each step out from the photo: blur the line (radius grows with distance), then fade it to the target
            (double Distance, double Opacity)[] fade = FadeToGreyProfile(gap);
            double rowsPerScreenPixel = length / photoLength;
            int steps = StretchSteps;
            var strip = new byte[steps * length * 4];
            byte[] targetBgr = { target.B, target.G, target.R };
            for (int k = 0; k < steps; k++)
            {
                double distance = gap * k / (steps - 1);
                double radius = StretchBlurGrowth * StretchBlurStrength * distance * rowsPerScreenPixel;
                double t = ProfileAt(fade, distance);
                // The strip's column (sides) or row (top/bottom) for this distance: the photo is on its far side for the
                // near strip, so its steps run backward
                int step = nearSide ? steps - 1 - k : k;
                for (int c = 0; c < 3; c++)
                {
                    double[] blurred = BoxBlur3(line[c], radius);
                    for (int i = 0; i < length; i++)
                    {
                        double value = blurred[i] * (1 - t) + targetBgr[c] * t;
                        int x = sides ? step : i;
                        int y = sides ? i : step;
                        int width = sides ? steps : length;
                        strip[(y * width + x) * 4 + c] = (byte)Math.Clamp(Math.Round(value), 0, 255);
                    }
                }
                for (int i = 0; i < length; i++)
                {
                    int x = sides ? step : i;
                    int y = sides ? i : step;
                    int width = sides ? steps : length;
                    strip[(y * width + x) * 4 + 3] = 255;
                }
            }
            int stripWidth = sides ? steps : length;
            int stripHeight = sides ? length : steps;
            var picture = BitmapSource.Create(stripWidth, stripHeight, 96, 96, PixelFormats.Bgra32, null, strip, stripWidth * 4);
            picture.Freeze();
            return picture;
        }

        // The opacity a fade profile gives at a distance (linear between its points)
        private static double ProfileAt((double Distance, double Opacity)[] profile, double distance)
        {
            if (distance <= profile[0].Distance) return profile[0].Opacity;
            for (int i = 1; i < profile.Length; i++)
            {
                if (distance <= profile[i].Distance)
                {
                    double span = profile[i].Distance - profile[i - 1].Distance;
                    double f = span <= 0 ? 1 : (distance - profile[i - 1].Distance) / span;
                    return profile[i - 1].Opacity + f * (profile[i].Opacity - profile[i - 1].Opacity);
                }
            }
            return profile[^1].Opacity;
        }

        // A smooth (near-Gaussian) blur of a line: three box blurs of the given radius, edges held at their end values
        private static double[] BoxBlur3(double[] values, double radius)
        {
            int r = (int)Math.Round(radius / 1.7);   // three boxes of this half-width spread about as much as the radius
            if (r < 1) return values;
            double[] result = values;
            for (int pass = 0; pass < 3; pass++)
            {
                int n = result.Length;
                var sums = new double[n + 1];
                for (int i = 0; i < n; i++) sums[i + 1] = sums[i] + result[i];
                var next = new double[n];
                for (int i = 0; i < n; i++)
                {
                    int lo = i - r, hi = i + r;
                    double total = sums[Math.Clamp(hi + 1, 0, n)] - sums[Math.Clamp(lo, 0, n)];
                    // beyond the ends, repeat the end values
                    if (lo < 0) total += -lo * result[0];
                    if (hi >= n) total += (hi - n + 1) * result[n - 1];
                    next[i] = total / (2 * r + 1);
                }
                result = next;
            }
            return result;
        }

        // Blurred copy: a blurred, dimmed copy of photo [index] covering the screen behind it, made as a finished picture
        private void UpdateBlurCopy(int index)
        {
            if (this.SlotStyles[index] != BackgroundStyle.Copy) return;
            Image blurImage = this.BlurImages[index];
            double width = this.RootContainer.ActualWidth;
            double height = this.RootContainer.ActualHeight;
            if (this.ImageControls[index].Source is not BitmapSource source || source.Width <= 0 || source.Height <= 0 ||
                width <= 0 || height <= 0)
                return;   // no photo yet, or not laid out yet; SizeChanged calls this again
            double radius = (this.FadeToGrey ? PlainBlurRadiusFadeToGrey : PlainBlurRadius) * BlurStrength;
            blurImage.Source = RenderBlurredBackground(
                Shrink(source, ZoomSourceSize / Math.Max(source.PixelWidth, source.PixelHeight)), width, height,
                1.15, radius / width);
            blurImage.Opacity = PlainBlurOpacity;
            this.PlainBlurEffects[index].Radius = 0;
            if (blurImage.RenderTransform is ScaleTransform zoom)
                zoom.ScaleX = zoom.ScaleY = 1;
        }

        // Zoom blur's background as a finished picture: a small copy of the photo scaled to cover a small canvas of
        // the screen's shape, zoomed in by ZoomScale (so the blur's soft edges fall outside the canvas), blurred, and
        // rendered once. Blurring at this size and stretching the result over the screen looks the same as blurring at
        // full size (it's all blur), but costs almost nothing, and the slide show then just shows a picture.
        private static BitmapSource RenderZoomBackground(BitmapSource smallPhoto, double screenWidth, double screenHeight) =>
            RenderBlurredBackground(smallPhoto, screenWidth, screenHeight, ZoomScale, ZoomBlurWidthFraction * ZoomBlurStrength);

        // A blurred background as a finished picture (used by zoom blur and the blurred copy): a small copy of the photo
        // scaled to cover a small canvas of the screen's shape, zoomed in by 'zoom' (so the blur's soft edges fall outside
        // the canvas), blurred by 'blurWidthFraction' of the width, and rendered once. Shown stretched over the screen, it
        // looks the same as blurring at full size, needs no live blur effect (whose intermediate picture WPF clips to the
        // screen's work area, leaving a band at the bottom), and costs almost nothing.
        private static BitmapSource RenderBlurredBackground(BitmapSource smallPhoto, double screenWidth, double screenHeight,
            double zoom, double blurWidthFraction)
        {
            const double canvasWidth = 480;
            double canvasHeight = Math.Max(1, Math.Round(canvasWidth * screenHeight / screenWidth));
            var photo = new Image
            {
                Source = smallPhoto,
                Stretch = Stretch.UniformToFill,
                Width = canvasWidth * zoom,
                Height = canvasHeight * zoom,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = new System.Windows.Media.Effects.BlurEffect
                {
                    Radius = blurWidthFraction * canvasWidth,
                    KernelType = System.Windows.Media.Effects.KernelType.Gaussian
                }
            };
            var canvas = new Grid { Width = canvasWidth, Height = canvasHeight, ClipToBounds = true, Background = Brushes.Black };
            canvas.Children.Add(photo);
            canvas.Measure(new Size(canvasWidth, canvasHeight));
            canvas.Arrange(new Rect(0, 0, canvasWidth, canvasHeight));
            var picture = new RenderTargetBitmap((int)canvasWidth, (int)canvasHeight, 96, 96, PixelFormats.Pbgra32);
            picture.Render(canvas);
            picture.Freeze();
            return picture;
        }

        // Zoom blur's edge blend: fills the layer just under the photo with the photo tiled as mirror images, lined up
        // with it (so each reflection meets its edge exactly), lightly blurred, and masked to fade out within
        // ZoomEdgeBlend of the photo's edges on whichever axis has empty space. The photo itself, drawn on top,
        // stays sharp.
        private static void UpdateEdgeBlend(System.Windows.Shapes.Rectangle edgeBlend, BitmapSource source, double width, double height)
        {
            if (ZoomEdgeBlend < 1)
            {
                edgeBlend.Fill = null;
                return;
            }
            Rect photo = PhotoRectOnScreen(source, width, height);
            // A quarter-size copy: it's blurred anyway, so it looks the same and is cheaper to draw
            var brush = new ImageBrush(Shrink(source, 0.25))
            {
                TileMode = TileMode.FlipXY,
                Stretch = Stretch.Fill,
                Viewport = photo,
                ViewportUnits = BrushMappingMode.Absolute
            };
            brush.Freeze();
            edgeBlend.Fill = brush;
            edgeBlend.Effect = new System.Windows.Media.Effects.BlurEffect
            {
                Radius = ZoomEdgeBlend * ZoomEdgeBlendBlur,
                KernelType = System.Windows.Media.Effects.KernelType.Gaussian,
                RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance
            };

            bool spaceAtSides = photo.Width < width - 1;
            double length = spaceAtSides ? width : height;
            double start = (spaceAtSides ? photo.Left : photo.Top) / length;
            double end = (spaceAtSides ? photo.Right : photo.Bottom) / length;
            double blend = ZoomEdgeBlend;
            edgeBlend.OpacityMask = MakeEdgeMask(spaceAtSides, start, end, length,
                (0, 1.0), (0.3 * blend, 0.75), (0.65 * blend, 0.3), (blend, 0.0));
        }

        // Zoom blur: if photo [index]'s shape differs enough from the screen's, fills the screen behind it with a
        // blurred, darkened copy (made from a small copy of the photo), and gives the photo a drop shadow; otherwise
        // shows the photo alone
        private void UpdateZoomBlur(int index)
        {
            if (this.SlotStyles[index] != BackgroundStyle.Zoom) return;
            Image photo = this.ImageControls[index];
            Image blurImage = this.BlurImages[index];
            double width = this.RootContainer.ActualWidth;
            double height = this.RootContainer.ActualHeight;
            if (photo.Source is not BitmapSource source || source.Width <= 0 || source.Height <= 0 || width <= 0 || height <= 0)
                return;   // no photo yet, or not laid out yet; SizeChanged calls this again

            // How the photo's shape compares with the screen's (1 = the same)
            double shapeRatio = source.Width / source.Height / (width / height);
            bool differs = shapeRatio < 1 - ZoomMinShapeDifference || shapeRatio > 1 / (1 - ZoomMinShapeDifference);
            System.Windows.Shapes.Rectangle edgeBlend = this.EdgeBlends[index];
            if (!differs)
            {
                blurImage.Source = null;
                blurImage.Visibility = Visibility.Collapsed;
                photo.Effect = null;
                edgeBlend.Fill = null;
                return;
            }
            UpdateEdgeBlend(edgeBlend, source, width, height);

            // A finished picture of the background, stretched over the screen: no live blur or zoom needed
            blurImage.Source = RenderZoomBackground(
                Shrink(source, ZoomSourceSize / Math.Max(source.PixelWidth, source.PixelHeight)), width, height);
            blurImage.Visibility = Visibility.Visible;
            blurImage.Opacity = ZoomBrightness;
            this.PlainBlurEffects[index].Radius = 0;
            if (blurImage.RenderTransform is ScaleTransform zoom)
                zoom.ScaleX = zoom.ScaleY = 1;
            photo.Effect = ZoomShadowOpacity <= 0 ? null : new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                Direction = 270,   // straight down
                ShadowDepth = ZoomShadowDepth,
                BlurRadius = ZoomShadowBlur,
                Opacity = ZoomShadowOpacity,
                RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance
            };
        }

        // Where a photo sits on a width x height screen: centred and scaled to fit (as Stretch="Uniform")
        private static Rect PhotoRectOnScreen(ImageSource source, double width, double height)
        {
            double scale = Math.Min(width / source.Width, height / source.Height);
            double photoWidth = source.Width * scale;
            double photoHeight = source.Height * scale;
            return new Rect((width - photoWidth) / 2, (height - photoHeight) / 2, photoWidth, photoHeight);
        }

        // Fade to grey's opacity profile: none at the photo's edge, thickening to solid at 'gap' (the screen's edge),
        // slowly at first so it doesn't read as a band
        private static (double Distance, double Opacity)[] FadeToGreyProfile(double gap)
        {
            double start = FadeGreyStart * gap;
            double span = gap - start;
            return new[] { (0.0, 0.0), (start, 0.0), (start + 0.35 * span, 0.3), (start + 0.7 * span, 0.75), (gap, 1.0) };
        }

        // Plain blurred background with fade to grey: masks the grey layer behind photo [index] to thicken toward the
        // screen's edges, on whichever axis has empty space; otherwise hides it
        private void UpdateBlurShade(int index)
        {
            System.Windows.Shapes.Rectangle shade = this.BlurShades[index];
            BackgroundStyle style = this.SlotStyles[index];
            bool show = this.FadeToGrey && (style == BackgroundStyle.Copy || style == BackgroundStyle.Zoom);
            double width = this.RootContainer.ActualWidth;
            double height = this.RootContainer.ActualHeight;
            if (!show || this.ImageControls[index].Source is not ImageSource source || source.Width <= 0 || source.Height <= 0
                || width <= 0 || height <= 0)
            {
                shade.Visibility = Visibility.Collapsed;
                return;
            }

            Rect photo = PhotoRectOnScreen(source, width, height);
            bool spaceAtSides = photo.Width < width - 1;
            double length = spaceAtSides ? width : height;
            double start = (spaceAtSides ? photo.Left : photo.Top) / length;
            double end = (spaceAtSides ? photo.Right : photo.Bottom) / length;
            double gap = spaceAtSides ? photo.Left : photo.Top;
            shade.Fill = new SolidColorBrush(style == BackgroundStyle.Zoom ? ZoomFadeGreyColour : FadeGreyColour);
            shade.OpacityMask = MakeEdgeMask(spaceAtSides, start, end, length, FadeToGreyProfile(gap));
            shade.Visibility = Visibility.Visible;
        }

        // Draw a mirror's layers (with their blurs) once into a cached picture, which fades and moves as is; otherwise
        // every frame of a fade re-runs several full-screen blurs, which stutters on a 4K screen. With Ken Burns,
        // cache at its zoom, so the photo stays sharp when zoomed in.
        private void SetMirrorCache(Grid mirror)
        {
            mirror.CacheMode = new BitmapCache
            {
                RenderAtScale = this.KenBurns ? KenBurnsZoom : 1,
                EnableClearType = false,
                SnapsToDevicePixels = false
            };
        }

        // B: turns the blurred background on or off, now and in the settings
        private void ToggleBlurredBackground()
        {
            bool on = !this.BlurredBackgroundOn;
            SetBlurredBackground(on);
            this.Settings.BlurredBackground = on;
            ShowNotice("Blurred background: " + (on ? "on" : "off"));
        }

        // K: turns Ken Burns on or off, now and in the settings. Turning it on starts it on the photo showing (zooming in,
        // so it doesn't jump); turning it off stops the motion where it is, and later photos don't move.
        private void ToggleKenBurns()
        {
            this.KenBurns = !this.KenBurns;
            this.Settings.KenBurns = this.KenBurns;
            if (this.KenBurns)
            {
                if (!_videoIsActive)
                    StartKenBurns(this.ImageControls[this.CurrentCtrlIndex], zoomInOnly: true);
            }
            else
            {
                SetKenBurnsPaused(true);
                this.KenBurnsClocks.Clear();   // so resuming the slide show doesn't restart them
            }
            // Cached layers are drawn at Ken Burns' zoom when it's on, so they stay sharp when zoomed in
            for (int i = 0; i < this.ImageControls.Length; i++)
            {
                if (this.SlotStyles[i] == BackgroundStyle.Mirror)
                    SetMirrorCache(this.MirrorLayers[i]);
                if (this.SlotStyles[i] == BackgroundStyle.Zoom)
                {
                    foreach (UIElement element in new UIElement[] { this.ImageControls[i], this.EdgeBlends[i] })
                        if (element.CacheMode is BitmapCache cache)
                            cache.RenderAtScale = this.KenBurns ? KenBurnsZoom : 1;
                }
            }
            ShowNotice("Ken Burns: " + (this.KenBurns ? "on" : "off"));
        }

        // Mirrored blur: creates the layers in a mirror grid, bottom to top: blur levels heaviest first, sharp, shade
        private static MirrorLayerSet BuildMirrorLayers(Grid mirror)
        {
            System.Windows.Shapes.Rectangle NewLayer() => new() { Margin = new Thickness(-MirrorOverhang) };
            var blurred = new System.Windows.Shapes.Rectangle[MirrorBlurLevels.Length];
            for (int level = MirrorBlurLevels.Length - 1; level >= 0; level--)
            {
                blurred[level] = NewLayer();
                blurred[level].Effect = new System.Windows.Media.Effects.BlurEffect
                {
                    Radius = MirrorBlurLevels[level].BlurRadius,
                    KernelType = System.Windows.Media.Effects.KernelType.Gaussian,
                    RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance
                };
                mirror.Children.Add(blurred[level]);
            }
            var layers = new MirrorLayerSet { Blurred = blurred, Sharp = NewLayer(), Shade = NewLayer() };
            layers.Shade.Fill = Brushes.Black;
            mirror.Children.Add(layers.Sharp);
            mirror.Children.Add(layers.Shade);
            return layers;
        }

        // Mirrored blur: fills the layers behind photo [index] with the photo tiled as mirror images in every direction,
        // lined up with where the photo sits on screen (centred, scaled to fit), so each reflection meets the photo's
        // edge exactly. Masks fade each layer with distance from the photo's edges, on whichever axis has empty space
        // (a scaled-to-fit photo leaves space either at the sides or at the top and bottom).
        private void UpdateMirror(int index)
        {
            if (this.SlotStyles[index] != BackgroundStyle.Mirror || this.MirrorLayerSets[index] is not MirrorLayerSet layers) return;
            if (this.ImageControls[index].Source is not BitmapSource source || source.Width <= 0 || source.Height <= 0) return;
            double width = this.RootContainer.ActualWidth;
            double height = this.RootContainer.ActualHeight;
            if (width <= 0 || height <= 0) return;  // not laid out yet; SizeChanged calls this again

            // Where the photo sits, in the rectangles' coordinates (they extend MirrorOverhang past each screen edge)
            Rect onScreen = PhotoRectOnScreen(source, width, height);
            double photoWidth = onScreen.Width;
            double photoHeight = onScreen.Height;
            double left = onScreen.Left + MirrorOverhang;
            double top = onScreen.Top + MirrorOverhang;
            var photoRect = new Rect(left, top, photoWidth, photoHeight);

            ImageBrush MakeMirrorBrush(BitmapSource image)
            {
                var brush = new ImageBrush(image)
                {
                    TileMode = TileMode.FlipXY,
                    Stretch = Stretch.Fill,
                    Viewport = photoRect,
                    ViewportUnits = BrushMappingMode.Absolute
                };
                brush.Freeze();
                return brush;
            }

            // Masks along whichever axis has empty space, as a function of distance outward from the photo's edges
            bool spaceAtSides = photoWidth < width - 1;
            double length = spaceAtSides ? width + 2 * MirrorOverhang : height + 2 * MirrorOverhang;
            double start = (spaceAtSides ? left : top) / length;
            double end = (spaceAtSides ? left + photoWidth : top + photoHeight) / length;
            // With fade to grey, distances shrink, so the reflections blur sooner
            double screenSide = Math.Min(width, height) / (this.FadeToGrey ? FadeToGreyMirrorSpeedUp : 1) / MirrorBlurStrength;
            LinearGradientBrush Mask(params (double Distance, double Opacity)[] profile) =>
                MakeEdgeMask(spaceAtSides, start, end, length, profile);

            // Sharp reflection: fully shown at the photo's edge, then easing out over 'sharp', revealing the lightest blur
            double sharp = MirrorSharpFraction * screenSide;
            layers.Sharp.Fill = MakeMirrorBrush(source);
            layers.Sharp.OpacityMask = Mask((0, 1.0), (0.25 * sharp, 0.75), (0.6 * sharp, 0.3), (sharp, 0.0));

            // Blur levels: each from a shrunken copy (each shrunk from the previous, which is cheaper than from the
            // full photo). A level is fully shown up to where the level above it has faded out, then fades out itself,
            // revealing the next, more blurred, level; the heaviest has no mask.
            BitmapSource shrunk = source;
            double shrunkSoFar = 1;
            double fadeStart = sharp;
            for (int level = 0; level < MirrorBlurLevels.Length; level++)
            {
                (double shrink, double blurRadius, double fadeOutFraction) = MirrorBlurLevels[level];
                shrunk = Shrink(shrunk, shrink / shrunkSoFar);
                shrunkSoFar = shrink;
                layers.Blurred[level].Fill = MakeMirrorBrush(shrunk);
                if (layers.Blurred[level].Effect is System.Windows.Media.Effects.BlurEffect blur)
                    blur.Radius = blurRadius * MirrorBlurStrength;   // (set here too, so the tuning window's changes apply)
                if (double.IsPositiveInfinity(fadeOutFraction))
                {
                    layers.Blurred[level].OpacityMask = null;
                }
                else
                {
                    // (kept beyond the previous level's fade, in case tuning sets them out of order)
                    double fadeOut = Math.Max(fadeOutFraction * screenSide, fadeStart + 1);
                    layers.Blurred[level].OpacityMask = Mask((0, 1.0), (fadeStart, 1.0), (fadeOut, 0.0));
                    fadeStart = fadeOut;
                }
            }

            if (this.FadeToGrey)
            {
                // Shade: dark grey, none at the photo's edge, solid at the screen's edge
                double gap = spaceAtSides ? onScreen.Left : onScreen.Top;
                layers.Shade.Fill = new SolidColorBrush(MirrorFadeGreyColour);
                layers.Shade.OpacityMask = Mask(FadeToGreyProfile(gap));
            }
            else
            {
                // Shade: black, none at the photo's edge, darkening gradually to MirrorShadeMax over 'shade'
                double shade = MirrorShadeFraction * Math.Min(width, height);
                layers.Shade.Fill = Brushes.Black;
                layers.Shade.OpacityMask = Mask((0, 0.0), (0.5 * shade, 0.35 * MirrorShadeMax), (shade, MirrorShadeMax));
            }
        }

        // A smaller copy of an image (scaled by 'factor', but at least a few pixels across), decoded once so drawing it is cheap
        private static BitmapSource Shrink(BitmapSource image, double factor)
        {
            factor = Math.Max(factor, 8.0 / Math.Min(image.PixelWidth, image.PixelHeight));
            if (factor >= 1) return image;
            var cached = new CachedBitmap(new TransformedBitmap(image, new ScaleTransform(factor, factor)),
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            cached.Freeze();
            return cached;
        }

        // An opacity mask that is the same on both sides of the photo: 'profile' gives the opacity at distances
        // (in pixels) outward from the photo's edges; between the edges (under the photo) it's the opacity at 0.
        // start/end are the photo's edges, and length the masked rectangle's length, along the axis with space.
        private static LinearGradientBrush MakeEdgeMask(bool horizontal, double start, double end, double length,
            params (double Distance, double Opacity)[] profile)
        {
            static Color Alpha(double opacity) => Color.FromArgb((byte)Math.Round(255 * opacity), 0, 0, 0);
            var mask = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = horizontal ? new Point(1, 0) : new Point(0, 1)
            };
            // Before the photo, farthest first; then after it, nearest first, so the offsets increase
            foreach ((double distance, double opacity) in profile.Reverse())
                mask.GradientStops.Add(new GradientStop(Alpha(opacity), Math.Max(0, start - distance / length)));
            foreach ((double distance, double opacity) in profile)
                mask.GradientStops.Add(new GradientStop(Alpha(opacity), Math.Min(1, end + distance / length)));
            mask.Freeze();
            return mask;
        }

        // Starts the Ken Burns effect on a newly shown photo: a slow zoom in or out, combined with a pan in a random
        // direction, lasting the slide's time. The pan never exceeds what the zoom adds, so a photo that fills the
        // screen never shows its edges. With the setting off, this just resets any earlier zoom and pan.
        private void StartKenBurns(Image image, bool zoomInOnly = false)
        {
            if (image.RenderTransform is not TransformGroup group ||
                group.Children[0] is not ScaleTransform scale ||
                group.Children[1] is not TranslateTransform translate)
                return;

            // Stop any earlier animation, returning to no zoom and no pan
            scale.ApplyAnimationClock(ScaleTransform.ScaleXProperty, null);
            scale.ApplyAnimationClock(ScaleTransform.ScaleYProperty, null);
            translate.ApplyAnimationClock(TranslateTransform.XProperty, null);
            translate.ApplyAnimationClock(TranslateTransform.YProperty, null);
            this.KenBurnsClocks.Remove(image);
            scale.ScaleX = scale.ScaleY = 1;
            translate.X = translate.Y = 0;

            if (!this.KenBurns) return;

            // Zoomed in, the photo is wider than the screen by (zoom - 1) x width, half of that on each side.
            // Use the screen area's size: the image itself may still be collapsed (after a video), so 0 wide.
            double angle = this.Random.NextDouble() * 2 * Math.PI;
            double panX = Math.Cos(angle) * (KenBurnsZoom - 1) / 2 * this.RootContainer.ActualWidth * 0.9;
            double panY = Math.Sin(angle) * (KenBurnsZoom - 1) / 2 * this.RootContainer.ActualHeight * 0.9;

            // Zoom in while panning away from the centre, or zoom out while panning back to it
            // (A photo already on screen when K turns this on must zoom in: zooming out would start with a jump)
            bool zoomIn = zoomInOnly || this.Random.Next(2) == 0;
            var duration = new Duration(TimeSpan.FromSeconds(this.Settings.Timing + KenBurnsExtraSeconds));
            AnimationClock zoomClock = (zoomIn
                ? new DoubleAnimation(1, KenBurnsZoom, duration)
                : new DoubleAnimation(KenBurnsZoom, 1, duration)).CreateClock();
            AnimationClock panXClock = (zoomIn
                ? new DoubleAnimation(0, panX, duration)
                : new DoubleAnimation(panX, 0, duration)).CreateClock();
            AnimationClock panYClock = (zoomIn
                ? new DoubleAnimation(0, panY, duration)
                : new DoubleAnimation(panY, 0, duration)).CreateClock();
            // Clocks (rather than BeginAnimation) so the motion can be paused and resumed
            scale.ApplyAnimationClock(ScaleTransform.ScaleXProperty, zoomClock);
            scale.ApplyAnimationClock(ScaleTransform.ScaleYProperty, zoomClock);
            translate.ApplyAnimationClock(TranslateTransform.XProperty, panXClock);
            translate.ApplyAnimationClock(TranslateTransform.YProperty, panYClock);
            this.KenBurnsClocks[image] = new[] { zoomClock, panXClock, panYClock };

            // A photo shown while paused (e.g. stepped to with the arrow keys) holds still at its starting view
            if (_isPaused)
                SetKenBurnsPaused(true);
        }

        // Freezes (paused) or continues the Ken Burns motion of the photos on screen, including one still fading out
        private void SetKenBurnsPaused(bool paused)
        {
            foreach (AnimationClock[] clocks in this.KenBurnsClocks.Values)
            {
                foreach (AnimationClock clock in clocks)
                {
                    if (paused)
                        clock.Controller?.Pause();
                    else
                        clock.Controller?.Resume();
                }
            }
        }

        // M pressed: enter folder mode using the current slide's folder, or leave it if already in it
        private void ToggleFolderMode()
        {
            if (this.IsFolderMode)
            {
                ExitFolderMode();
                return;
            }
            if (this.CurrentSlidePath == null) return;

            string? folder = Path.GetDirectoryName(this.CurrentSlidePath);
            if (folder == null) return;

            // Every other file in that folder (not its sub-folders), in random order.
            // The current slide counts as already shown.
            List<string> files = this.MediaPathsList
                .Where(f => string.Equals(Path.GetDirectoryName(f), folder, StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(f, this.CurrentSlidePath, StringComparison.OrdinalIgnoreCase))
                .OrderBy(_ => this.Random.Next())
                .ToList();

            this.FolderModeFolder = folder;
            this.FolderModeQueue = new Queue<string>(files);
        }

        private void ExitFolderMode()
        {
            this.FolderModeQueue = null;
            this.FolderModeFolder = null;
        }

        // In folder mode, returns the next existing file from the folder's queue. Returns null when not in folder mode,
        // or when the folder's files have all been shown, in which case folder mode ends and random play resumes.
        private string? PickNextFolderModeSlide()
        {
            if (this.FolderModeQueue == null) return null;
            while (this.FolderModeQueue.Count > 0)
            {
                string candidate = this.FolderModeQueue.Dequeue();
                if (File.Exists(candidate))
                    return candidate;
            }
            ExitFolderMode();
            return null;
        }

        private void StartClipTimer()
        {
            StopClipTimer();
            if (!Settings.ClipVideos || _isPaused) return;
            _clipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Settings.ClipDuration) };
            _clipTimer.Tick += (s, e) => { StopClipTimer(); ShowSlide(); };
            _clipTimer.Start();
        }

        private void StopClipTimer()
        {
            _clipTimer?.Stop();
            _clipTimer = null;
        }

        // imgOld is the currently displayed image control, passed so it can be cross-dissolved out.
        private void ShowVideoSlide(string path, Image imgOld)
        {
            TimerChangeSlide.Stop();
            TimerResumeAfterPause.Stop();

            bool wasShowingVideo = _videoIsActive;
            _videoIsActive = true;

            if (!wasShowingVideo)
            {
                // Image → Video: render at opacity 0, start the cross-dissolve only after the first
                // frame is decoded (MediaOpened) so the image never fades into a blank player.
                VideoPlayer.Opacity = 0;
                VideoPlayer.Visibility = Visibility.Visible;
                InputBlockingOverlay.Visibility = Visibility.Visible;

                string capturedPath = path;
                EventHandler<Unosquare.FFME.Common.MediaOpenedEventArgs>? onOpened = null;
                onOpened = (s, e) =>
                {
                    VideoPlayer.MediaOpened -= onOpened;
                    if (!_videoIsActive || VideoPlayer.Source != capturedPath) return;

                    var dur = new Duration(TimeSpan.FromSeconds(0.75));
                    var fadeIn  = new DoubleAnimation(0, 1, dur);
                    var fadeOut = new DoubleAnimation(1, 0, dur);

                    fadeOut.Completed += (_, _) =>
                    {
                        if (!_videoIsActive) return;
                        Image1.BeginAnimation(UIElement.OpacityProperty, null);
                        Image2.BeginAnimation(UIElement.OpacityProperty, null);
                        Image1.Visibility = Visibility.Collapsed;
                        Image2.Visibility = Visibility.Collapsed;
                        Image1.Opacity = 1;
                        Image2.Opacity = 1;
                        // Transition complete: show controls if paused, else start clip timer.
                        if (_isPaused)
                            ShowVideoControls();
                        else
                            StartClipTimer();
                    };

                    imgOld.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                    VideoPlayer.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                };
                VideoPlayer.MediaOpened += onOpened;
                _ = VideoPlayer.Open(path);
            }
            else if (VideoPlayer.UseDualBuffer && !_isPaused)
            {
                // Video → Video, playing: seamless dual-buffer swap with internal cross-dissolve.
                _ = VideoPlayer.OpenDualBuffer(path);
                StartClipTimer();
            }
            else
            {
                // Video → Video, paused (or no dual buffer): regular open.
                // Hide controls during load, then restore after MediaOpened.
                if (_isPaused) HideVideoControls();

                string capturedPath = path;
                EventHandler<Unosquare.FFME.Common.MediaOpenedEventArgs>? onOpened = null;
                onOpened = (s, e) =>
                {
                    VideoPlayer.MediaOpened -= onOpened;
                    if (!_videoIsActive || VideoPlayer.Source != capturedPath) return;
                    if (_isPaused)
                        ShowVideoControls();
                    else
                        StartClipTimer();
                };
                VideoPlayer.MediaOpened += onOpened;
                _ = VideoPlayer.Open(path);
            }
        }

        #endregion

        #region Video player event handlers

        private void VideoPlayer_MediaEnded(object? sender, EventArgs e)
        {
            StopClipTimer();
            if (_isPaused) return;  // req 1g: never auto-transition while paused
            ShowSlide();
        }

        private void VideoPlayer_MediaFailed(object? sender, Unosquare.FFME.Common.MediaFailedEventArgs e)
        {
            ShowSlide();  // always skip past a broken video
        }

        private async void VideoPlayer_PlayPauseClicked(object? sender, EventArgs e)
        {
            if (VideoPlayer.IsPlaying)
                await VideoPlayer.Pause();
            else
                await VideoPlayer.Play();
        }

        #endregion

        #region UI Callbacks

        private void TimerChangeSlide_Tick(object? sender, EventArgs e)
        {
            this.ShowSlide();
        }

        private void TimerResumeAfterPause_Tick(object? sender, EventArgs e)
        {
            if (pauseCountDown > 0)
            {
                pauseCountDown -= 2;
            }
            else
            {
                // Countdown expired: always advance to the next slide regardless of what is showing.
                _isPaused = false;
                TimerResumeAfterPause.Stop();
                VideoPlayer.IsMuted = true;
                SetKenBurnsPaused(false);
                if (_videoIsActive)
                    HideVideoControls();
                TimerChangeSlide.Start();
                ShowSlide();
                return;
            }
            this.DisplayText.Text = DisplayTextBasedOnSettings(this.Settings, this.CurrentSlidePath, !_isPaused);
        }

        // Also called by the Blackout windows on the other screens
        public void Window_MouseMove(object? sender, MouseEventArgs e)
        {
            if (this.IsPreviewMode) return;

            // WPF also raises MouseMove when what is under a still mouse changes (e.g., a new slide appears),
            // so only a change in the cursor's screen position counts as the mouse moving
            System.Drawing.Point position = System.Windows.Forms.Cursor.Position;
            if (position == this.LastCursorPosition) return;
            this.LastCursorPosition = position;
            ShowCursorUntilInactive();
        }

        // Shows the cursor, and hides it again after HideCursorAfterSeconds unless this is called again before then
        private void ShowCursorUntilInactive()
        {
            ShowCursor();
            this.TimerHideCursor.Stop();
            this.TimerHideCursor.Start();
        }

        public void Window_MouseDown(object? sender, MouseButtonEventArgs e)
        {
            if (this.IsPreviewMode) return;
            // A click while the help shows just hides it
            if (_helpShowing)
            {
                e.Handled = true;
                CancelPendingExit();
                HideHelp();
                return;
            }
            // When paused on a video, clicks on this screen reach the video controls, not screensaver exit
            if (_isPaused && _videoIsActive && sender is not Blackout) return;
            // The overlay and the window both handle MouseDown; stop the click reaching the second one
            e.Handled = true;
            RequestExit();
        }

        // Exits, or, if the Confirm Exit setting is on, exits only when this is the second non-shortcut key or
        // mouse press within ExitConfirmSeconds. The first press clicks and shows a notice instead.
        private void RequestExit()
        {
            if (!this.ConfirmExit || this.ExitIsPending)
            {
                Application.Current.Shutdown();
                return;
            }

            this.ExitIsPending = true;
            this.TimerExitConfirm.Stop();
            this.TimerExitConfirm.Start();
            PlayExitBeep();

            ShowNotice("To exit, press a key or click again", ExitConfirmSeconds);
        }

        // ? or H: shows what the slide show does and its shortcut keys (the same text as the Settings dialog), holding
        // the slide show while it's read. It hides after HelpSeconds or at the next key or click.
        private void ShowHelp()
        {
            // Sized from the display text's font size, so it suits the screen; the width is limited so the
            // descriptions wrap into a readable column
            double fontSize = Math.Max(16, this.Settings.DisplayFontSize * 0.8);
            this.HelpOverlay.MaxWidth = Math.Min(this.ActualWidth * 0.85, fontSize * 48);
            this.HelpGrid.Children.Clear();
            this.HelpGrid.RowDefinitions.Clear();

            AddHeading("What it does", topMargin: 0);
            foreach (string item in HelpText.WhatItDoes)
                AddBullet(item);
            AddHeading("Shortcut keys", topMargin: 14);
            foreach ((string keys, string action) in HelpText.Shortcuts)
                AddRow(keys, action);

            void AddHeading(string text, double topMargin)
            {
                TextBlock heading = MakeText(text, Brushes.White, bold: true);
                heading.Margin = new Thickness(0, topMargin, 0, 6);
                Grid.SetColumnSpan(heading, 2);
                AddToNewRow(heading);
            }

            // A bullet point across both columns, its text just after the bullet (not lined up with the shortcuts'
            // descriptions), with a little space below it
            void AddBullet(string text)
            {
                TextBlock bullet = MakeText("•", Brushes.Gold, bold: true);
                bullet.Margin = new Thickness(0, 0, 10, 0);
                DockPanel.SetDock(bullet, Dock.Left);
                TextBlock body = MakeText(text, Brushes.White, bold: false);
                body.TextWrapping = TextWrapping.Wrap;
                var panel = new DockPanel { Margin = new Thickness(0, 2, 0, 8) };
                panel.Children.Add(bullet);
                panel.Children.Add(body);
                Grid.SetColumnSpan(panel, 2);
                AddToNewRow(panel);
            }

            void AddRow(string keys, string action)
            {
                TextBlock keyText = MakeText(keys, Brushes.Gold, bold: true);
                keyText.Margin = new Thickness(0, 2, 24, 2);
                TextBlock actionText = MakeText(action, Brushes.White, bold: false);
                actionText.Margin = new Thickness(0, 2, 0, 2);
                actionText.TextWrapping = TextWrapping.Wrap;
                Grid.SetColumn(actionText, 1);
                AddToNewRow(keyText, actionText);
            }

            TextBlock MakeText(string text, Brush foreground, bool bold) => new()
            {
                Text = text, Foreground = foreground, FontFamily = new FontFamily("Segoe UI"), FontSize = fontSize,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal
            };

            void AddToNewRow(params UIElement[] elements)
            {
                int row = this.HelpGrid.RowDefinitions.Count;
                this.HelpGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                foreach (UIElement element in elements)
                {
                    Grid.SetRow(element, row);
                    this.HelpGrid.Children.Add(element);
                }
            }

            // Show it at once, even if an earlier one is still fading out
            this.HelpOverlay.BeginAnimation(UIElement.OpacityProperty, null);
            this.HelpOverlay.Opacity = 1;
            this.HelpOverlay.Visibility = Visibility.Visible;
            _helpShowing = true;
            PauseForHelp();
            this.TimerHideHelp.Stop();
            this.TimerHideHelp.Start();
        }

        // Fades the help out and resumes the slide show if the help paused it
        private void HideHelp()
        {
            this.TimerHideHelp.Stop();
            if (!_helpShowing) return;
            _helpShowing = false;

            var fade = new DoubleAnimation(this.HelpOverlay.Opacity, 0, new Duration(TimeSpan.FromSeconds(HelpFadeSeconds)));
            fade.Completed += (_, _) =>
            {
                if (_helpShowing) return;   // shown again while fading
                this.HelpOverlay.BeginAnimation(UIElement.OpacityProperty, null);
                this.HelpOverlay.Opacity = 1;
                this.HelpOverlay.Visibility = Visibility.Collapsed;
            };
            this.HelpOverlay.BeginAnimation(UIElement.OpacityProperty, fade);
            ResumeAfterHelp();
        }

        // Holds a playing slide show while the help shows: no slide changes, Ken Burns motion and any video paused.
        // Unlike a Space pause it doesn't unmute or show video controls, and has no auto-resume countdown.
        // A show already paused with Space is left as it is.
        private void PauseForHelp()
        {
            if (_isPaused) return;
            _pausedForHelp = true;
            _isPaused = true;
            TimerChangeSlide.Stop();
            StopClipTimer();
            SetKenBurnsPaused(true);
            if (_videoIsActive)
                _ = VideoPlayer.Pause();
        }

        private void ResumeAfterHelp()
        {
            if (!_pausedForHelp) return;
            _pausedForHelp = false;
            _isPaused = false;
            SetKenBurnsPaused(false);
            if (_videoIsActive)
            {
                // A video that finished opening while held may have shown its paused controls
                HideVideoControls();
                _ = VideoPlayer.Play();
                StartClipTimer();
            }
            else
            {
                TimerChangeSlide.Start();
            }
        }

        // Shows a short notice at the bottom centre: fully visible for a second, then fading away over the rest of
        // 'seconds'. Used for the exit confirmation and for the B and K toggles.
        private void ShowNotice(string text, double seconds = 2)
        {
            this.ExitNoticeText.Text = text;
            this.ExitNotice.Visibility = Visibility.Visible;
            var fade = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(seconds) };
            fade.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1))));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(seconds))));
            this.ExitNotice.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private void CancelPendingExit()
        {
            this.TimerExitConfirm.Stop();
            this.ExitIsPending = false;
            this.ExitNotice.BeginAnimation(UIElement.OpacityProperty, null);
            this.ExitNotice.Visibility = Visibility.Collapsed;
        }

        private static void PlayExitBeep()
        {
            try
            {
                ExitBeep ??= CreateExitBeep();
                ExitBeep.Play();  // asynchronous
            }
            catch
            {
                // No sound device: the notice is still shown
            }
        }

        // A soft, crisp tick: a very short, quiet 1200 Hz burst with a faint octave above it, which dies away in a few
        // hundredths of a second. Generated here, so it doesn't depend on any sound file being installed.
        private static SoundPlayer CreateExitBeep()
        {
            const int sampleRate = 44100;
            const double seconds = 0.04;
            int sampleCount = (int)(sampleRate * seconds);
            int dataLength = sampleCount * 2;

            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
            {
                writer.Write("RIFF"u8);
                writer.Write(36 + dataLength);
                writer.Write("WAVE"u8);
                writer.Write("fmt "u8);
                writer.Write(16);                 // fmt chunk size
                writer.Write((short)1);           // PCM
                writer.Write((short)1);           // mono
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);     // bytes per second
                writer.Write((short)2);           // block align
                writer.Write((short)16);          // bits per sample
                writer.Write("data"u8);
                writer.Write(dataLength);
                for (int i = 0; i < sampleCount; i++)
                {
                    double t = (double)i / sampleRate;
                    // 1 ms fade-in (avoids a harsh pop), then a fast decay
                    double envelope = Math.Min(1.0, t / 0.001) * Math.Exp(-t * 150);
                    double tone = (Math.Sin(2 * Math.PI * 1200 * t) + 0.1 * Math.Sin(2 * Math.PI * 2400 * t)) / 1.1;
                    writer.Write((short)(tone * envelope * 0.22 * short.MaxValue));
                }
            }
            stream.Position = 0;
            var player = new SoundPlayer(stream);
            player.Load();
            return player;
        }

        public void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (this.IsPreviewMode) return;

            if (e.Key == Key.Escape)
            {
                Application.Current.Shutdown();
                return;
            }

            // A shortcut key is obeyed as usual and cancels a pending exit
            // Shift on its own does nothing, so it can be held to type ? (and isn't taken as a press to exit)
            if (e.Key is Key.LeftShift or Key.RightShift)
            {
                e.Handled = true;
                return;
            }

            // While the help shows, any key (other than Esc) just hides it. A held-down key's repeats are ignored, so
            // holding the key that showed it doesn't hide it at once.
            if (_helpShowing)
            {
                e.Handled = true;
                CancelPendingExit();
                if (!e.IsRepeat) HideHelp();
                return;
            }

            if (e.Key is Key.Space or Key.Left or Key.Right or Key.End or Key.E or Key.M or Key.B or Key.K or Key.OemQuestion or Key.H)
                CancelPendingExit();

            switch (e.Key)
            {
                case Key.Space:
                    TogglePlay();
                    if (!_isPaused)
                    {
                        // Resumed: the slide show runs without a cursor
                        this.TimerHideCursor.Stop();
                        HideCursor();
                    }
                    else if (_videoIsActive)
                    {
                        // Paused on a video: show the cursor so its controls can be used
                        ShowCursorUntilInactive();
                    }
                    break;
                case Key.Left:
                    Navigate(DirectionEnum.Previous);
                    break;
                case Key.Right:
                    Navigate(DirectionEnum.Next);
                    break;
                case Key.End:
                case Key.E:
                    GoToNewestSlide();
                    break;
                case Key.M:
                    ToggleFolderMode();
                    break;
                case Key.B:
                    if (!e.IsRepeat) ToggleBlurredBackground();
                    break;
                case Key.K:
                    if (!e.IsRepeat) ToggleKenBurns();
                    break;
                case Key.OemQuestion:   // the ? / key, with or without Shift
                case Key.H:
                    if (!e.IsRepeat) ShowHelp();
                    break;
                default:
                    e.Handled = true;
                    // Holding a key down repeats it; only a fresh press counts towards exiting
                    if (e.IsRepeat) return;
                    RequestExit();
                    return;
            }
            e.Handled = true;  // prevent children (e.g. focused buttons, library frame-stepper) from also acting
            this.DisplayText.Text = DisplayTextBasedOnSettings(this.Settings, this.CurrentSlidePath, !_isPaused);
        }

        private async void Window_Closing(object? sender, CancelEventArgs e)
        {
            // The Advanced window's hidden slide show just closes, without ending the app (Settings is still open)
            if (this.IsTuneMode) return;
            if (_isClosing) return;
            e.Cancel = true;
            _isClosing = true;
            this.TimerHideCursor.Stop();
            ShowCursor();
            try { await VideoPlayer.Close(); } catch { }
            Application.Current.Shutdown();
        }

        #endregion

        #region Utilities

        // Mouse.OverrideCursor applies to all of this application's windows, including the Blackout windows
        private static void HideCursor()
        {
            Mouse.OverrideCursor = Cursors.None;
            // OverrideCursor only takes effect when Windows next asks for the cursor, usually when the mouse moves,
            // so also remove the cursor now
            Win32API.SetCursor(IntPtr.Zero);
        }

        private static void ShowCursor() => Mouse.OverrideCursor = null;

        private static ImageSource CreateImageSource(string file, bool forcePreLoad)
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            BitmapSource result = ApplyExifOrientation(frame);
            result.Freeze();
            return result;
        }

        private static BitmapSource ApplyExifOrientation(BitmapFrame frame)
        {
            const string orientationQuery = "/app1/ifd/{ushort=274}";
            if (frame.Metadata is not BitmapMetadata metadata ||
                !metadata.ContainsQuery(orientationQuery) ||
                metadata.GetQuery(orientationQuery) is not ushort orientation ||
                orientation <= 1)
            {
                return frame;
            }

            return orientation switch
            {
                2 => new TransformedBitmap(frame, new ScaleTransform(-1, 1)),
                3 => new TransformedBitmap(frame, new RotateTransform(180)),
                4 => new TransformedBitmap(frame, new ScaleTransform(1, -1)),
                5 => ChainTransforms(frame, new RotateTransform(90), new ScaleTransform(-1, 1)),
                6 => new TransformedBitmap(frame, new RotateTransform(90)),
                7 => ChainTransforms(frame, new RotateTransform(270), new ScaleTransform(-1, 1)),
                8 => new TransformedBitmap(frame, new RotateTransform(270)),
                _ => frame
            };
        }

        private static TransformedBitmap ChainTransforms(BitmapSource src, Transform first, Transform second)
        {
            var step1 = new TransformedBitmap(src, first);
            step1.Freeze();
            return new TransformedBitmap(step1, second);
        }

        private static string GetPauseString()
        {
            return $" - paused {new string('.', pauseCountDown <= 0 ? 1 : pauseCountDown / 2)}";
        }

        private string DisplayTextBasedOnSettings(Settings settings, string? path, bool isPlaying)
        {
            if (path == null) return string.Empty;
            // The help holds the show only while it's read, so the caption doesn't say paused
            if (_pausedForHelp) isPlaying = true;

            // "paused" holds every suffix: the folder-mode note, then the pause dots
            string paused = (this.IsFolderMode ? $" - folder mode ({this.FolderModeQueue!.Count} left)" : string.Empty)
                          + (isPlaying ? string.Empty : GetPauseString());

            if (settings.ShowFileName == false)
                return string.Empty + paused;

            if (settings.DisplayByFileName)
                return Path.GetFileName(path) + paused;

            if (settings.DisplayByFolderName)
            {
                string? foldername = Path.GetFileName(Path.GetDirectoryName(path));
                string filename = Path.GetFileName(path);
                return foldername != null ? foldername + paused : filename + paused;
            }

            if (settings.DisplayByFolderFileName)
            {
                string? foldername = Path.GetFileName(Path.GetDirectoryName(path));
                string filename = Path.GetFileName(path);
                return foldername == null
                    ? filename + paused
                    : Path.Combine(foldername, filename) + paused;
            }

            return path + paused;
        }

        #endregion
    }
}
