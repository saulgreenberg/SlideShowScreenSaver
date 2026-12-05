using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SlideShowScreenSaver
{
    /// <summary>
    /// A developer window (started with /tune [photo]) for adjusting the blurred backgrounds' look on a chosen photo.
    /// It hosts a MainWindow's content, so the preview uses the slide show's real drawing code. The preview is drawn at
    /// the primary screen's full size and scaled down to fit, so blur radii (in pixels) look as they will on screen.
    /// "Copy values" puts the current values on the clipboard, to be made the defaults in MainWindow.xaml.cs.
    /// Changes here aren't saved, except the three checkboxes, which are the normal settings.
    /// </summary>
    public class TuneWindow : Window
    {
        private readonly Settings Settings;
        private readonly MainWindow SlideShow;
        private readonly CheckBox BlurredBox;
        private readonly RadioButton CopyStyle;
        private readonly RadioButton ZoomStyle;
        private readonly RadioButton MirroredStyle;
        private readonly RadioButton ChooseStyle;
        private readonly RadioButton StretchStyle;
        private readonly CheckBox FadeToGreyBox;
        private readonly TextBlock ValuesText;
        private readonly DispatcherTimer ApplyTimer;   // applies changes shortly after a slider stops moving
        private TextBlock PhotoName = null!;

        // The sliders and how to read their values, and the values the window started with, for Reset
        private readonly List<(Slider Slider, Func<double> Get)> Sliders = new();
        private readonly Action RestoreStartingValues = CaptureValues();

        // Portrait photos found in the slide show's folders, and the one showing
        // Photos found in the slide show's folders, by shape, not yet shown; and the photos shown, for Back
        private readonly Queue<string> Portraits = new();
        private readonly Queue<string> Landscapes = new();
        private readonly HashSet<string> Checked = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> Shown = new();
        private int ShownIndex = -1;
        private readonly Random Random = new();

        public TuneWindow(Settings settings, string? photo)
        {
            this.Settings = settings;
            this.Title = "Slide Show Screensaver - background tuning";
            this.Width = 1500;
            this.Height = 900;
            this.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            // The slide show's own window is never shown, so it wouldn't end the app; closing this window does
            this.Closed += (_, _) => Application.Current.Shutdown();

            // Without a photo given, show portrait photos from the slide show's folders (the case the background is for)
            if (photo == null)
            {
                FindMore(portrait: true);
                if (this.Portraits.Count > 0)
                {
                    photo = this.Portraits.Dequeue();
                    this.Shown.Add(photo);
                    this.ShownIndex = 0;
                }
            }
            photo ??= ChoosePhoto();
            if (photo == null)
            {
                this.Loaded += (_, _) => Close();
                this.SlideShow = null!;
                this.BlurredBox = this.FadeToGreyBox = null!;
                this.CopyStyle = this.ZoomStyle = this.MirroredStyle = this.ChooseStyle = this.StretchStyle = null!;
                this.ValuesText = null!;
                this.ApplyTimer = null!;
                return;
            }

            // The slide show's content, taken out of its (never shown) window and drawn at the screen's full size
            this.SlideShow = new MainWindow(settings, isPreviewMode: false, tunePhoto: photo);
            var slideShowContent = this.SlideShow.RootContainer;
            this.SlideShow.Content = null;
            var screenSized = new Border
            {
                Width = SystemParameters.PrimaryScreenWidth,
                Height = SystemParameters.PrimaryScreenHeight,
                ClipToBounds = true,   // the backgrounds extend past the screen's edges, as on a real screen they're cut off
                Child = slideShowContent
            };
            var preview = new Border
            {
                Background = Brushes.Black,
                Child = new Viewbox { Stretch = Stretch.Uniform, Child = screenSized }
            };

            this.ApplyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            this.ApplyTimer.Tick += (_, _) => { this.ApplyTimer.Stop(); Apply(); };

            // Controls
            var panel = new StackPanel { Margin = new Thickness(10) };
            var previous = new Button { Content = "◀ Previous", Padding = new Thickness(6, 3, 6, 3), ToolTip = "Go back to the photo shown before this one" };
            var next = new Button { Content = "Next portrait ▶", Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(6, 0, 0, 0), ToolTip = "Show another portrait photo from your slide show folders" };
            var choose = new Button { Content = "Choose photo…", Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(6, 0, 0, 0), ToolTip = "Pick a specific photo to try" };
            var nextLandscape = new Button
            {
                Content = "Next landscape ▶", Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(6, 0, 0, 0),
                ToolTip = "Show another landscape photo from your slide show folders"
            };
            previous.Click += (_, _) => Back();
            next.Click += (_, _) => Next(portrait: true);
            nextLandscape.Click += (_, _) => Next(portrait: false);
            choose.Click += (_, _) =>
            {
                if (ChoosePhoto() is string path)
                    ShowPhoto(path);
            };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(previous);
            buttons.Children.Add(next);
            buttons.Children.Add(nextLandscape);
            panel.Children.Add(buttons);
            choose.Margin = new Thickness(0, 4, 0, 0);
            choose.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(choose);
            this.PhotoName = new TextBlock { Margin = new Thickness(0, 4, 0, 10), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray };
            panel.Children.Add(this.PhotoName);
            this.PhotoName.Text = photo;

            this.BlurredBox = AddCheckBox(panel, "Blurred background", settings.BlurredBackground,
                "Fill the empty space around the photo. (Your real setting: also changes the screensaver.)");
            // The style: mirrored edges takes precedence over zoom blur, as in the slide show. (Your real setting.)
            this.CopyStyle = AddStyle(panel, "Blurred copy", !settings.ChooseByAspect && !settings.StretchEdges && !settings.MirroredBlur && !settings.ZoomBlur,
                "A blurred, dimmed copy of the photo behind it. (Your real setting.)");
            this.ZoomStyle = AddStyle(panel, "Zoom blur", !settings.ChooseByAspect && !settings.StretchEdges && !settings.MirroredBlur && settings.ZoomBlur,
                "A zoomed-in, heavily blurred copy covering the screen, with a drop shadow under the photo; only when the photo's shape differs noticeably from the screen's. (Your real setting.)");
            this.StretchStyle = AddStyle(panel, "Stretched edges", !settings.ChooseByAspect && settings.StretchEdges,
                "The photo's edge pixels stretched out to the screen's edge, blurred more the further out, fading to grey. (Your real setting.)");
            this.ChooseStyle = AddStyle(panel, "Choose by aspect", settings.ChooseByAspect,
                "Picks zoom blur or mirrored edges for each photo by its shape: on a landscape screen, landscape photos with space at their sides get mirrored edges; others get zoom blur. The sliders above follow the style used for the photo showing. (Your real setting.)");
            this.MirroredStyle = AddStyle(panel, "Mirrored edges", !settings.ChooseByAspect && !settings.StretchEdges && settings.MirroredBlur,
                "Mirror images of the photo's edges, sharp at first and then blurred. (Your real setting.)");
            this.FadeToGreyBox = AddCheckBox(panel, "Fade to dark grey at the screen edges", settings.FadeToGrey,
                "Blur more strongly, and fade from the photo's edge to solid grey at the screen's edge. (Your real setting.)");

            // Each style has its own grey and blur strength; these two sliders show and change those of the selected style
            AddHeading(panel, "Main adjustments (for the selected style)");
            byte startGrey = MainWindow.FadeGreyLevel, startZoomGrey = MainWindow.ZoomFadeGreyLevel, startMirrorGrey = MainWindow.MirrorFadeGreyLevel;
            double startStrength = MainWindow.BlurStrength, startZoomStrength = MainWindow.ZoomBlurStrength, startMirrorStrength = MainWindow.MirrorBlurStrength;
            byte startStretchGrey = MainWindow.StretchFadeGreyLevel;
            double startStretchStrength = MainWindow.StretchBlurStrength;
            AddSlider(panel, "Grey (0 = black, 200 = light grey)",
                "The colour the empty space fades to at the screen's edges, for the selected style. Needs 'Fade to dark grey' ticked.",
                0, 200,
                () => IsStretchSelected ? MainWindow.StretchFadeGreyLevel : IsZoomSelected ? MainWindow.ZoomFadeGreyLevel : IsMirroredSelected ? MainWindow.MirrorFadeGreyLevel : MainWindow.FadeGreyLevel,
                v =>
                {
                    byte grey = (byte)Math.Round(v);
                    if (IsStretchSelected) MainWindow.StretchFadeGreyLevel = grey;
                    else if (IsZoomSelected) MainWindow.ZoomFadeGreyLevel = grey;
                    else if (IsMirroredSelected) MainWindow.MirrorFadeGreyLevel = grey;
                    else MainWindow.FadeGreyLevel = grey;
                },
                "", wholeNumbers: true,
                start: () => IsStretchSelected ? startStretchGrey : IsZoomSelected ? startZoomGrey : IsMirroredSelected ? startMirrorGrey : startGrey);
            AddSlider(panel, "Blur strength",
                "Scales the selected style's blur. 2 = twice as blurry; with mirrored edges, the reflections also turn blurry in half the distance.",
                0.25, 4,
                () => IsStretchSelected ? MainWindow.StretchBlurStrength : IsZoomSelected ? MainWindow.ZoomBlurStrength : IsMirroredSelected ? MainWindow.MirrorBlurStrength : MainWindow.BlurStrength,
                v =>
                {
                    if (IsStretchSelected) MainWindow.StretchBlurStrength = v;
                    else if (IsZoomSelected) MainWindow.ZoomBlurStrength = v;
                    else if (IsMirroredSelected) MainWindow.MirrorBlurStrength = v;
                    else MainWindow.BlurStrength = v;
                },
                "×", start: () => IsStretchSelected ? startStretchStrength : IsZoomSelected ? startZoomStrength : IsMirroredSelected ? startMirrorStrength : startStrength);

            AddHeading(panel, "Mirrored edges");
            AddSlider(panel, "Sharp reflection fades out by",
                "How far from the photo's edge the unblurred reflection lasts, as a fraction of the screen's height.",
                0, 0.3, () => MainWindow.MirrorSharpFraction, v => MainWindow.MirrorSharpFraction = v, "screen");
            AddSlider(panel, "Light blur: radius", "How blurry the first (lightest) blur level is, in pixels.",
                0, 60, () => MainWindow.MirrorBlurLevels[0].BlurRadius, v => MainWindow.MirrorBlurLevels[0].BlurRadius = v, "px");
            AddSlider(panel, "Light blur fades out by", "How far from the photo the light blur gives way to the medium blur (fraction of screen height).",
                0.02, 1, () => MainWindow.MirrorBlurLevels[0].FadeOut, v => MainWindow.MirrorBlurLevels[0].FadeOut = v, "screen");
            AddSlider(panel, "Medium blur: radius", "How blurry the second blur level is, in pixels.",
                0, 80, () => MainWindow.MirrorBlurLevels[1].BlurRadius, v => MainWindow.MirrorBlurLevels[1].BlurRadius = v, "px");
            AddSlider(panel, "Medium blur fades out by", "How far from the photo the medium blur gives way to the heavy blur (fraction of screen height).",
                0.02, 1.5, () => MainWindow.MirrorBlurLevels[1].FadeOut, v => MainWindow.MirrorBlurLevels[1].FadeOut = v, "screen");
            AddSlider(panel, "Heavy blur: radius", "How blurry the outermost blur level is, in pixels. It fills everything beyond the medium blur.",
                0, 120, () => MainWindow.MirrorBlurLevels[2].BlurRadius, v => MainWindow.MirrorBlurLevels[2].BlurRadius = v, "px");
            AddSlider(panel, "Darkening reaches (no grey fade)",
                "Without 'Fade to dark grey': how far from the photo the reflections darken, as a fraction of screen height.",
                0.02, 1, () => MainWindow.MirrorShadeFraction, v => MainWindow.MirrorShadeFraction = v, "screen");
            AddSlider(panel, "Darkness (no grey fade)", "Without 'Fade to dark grey': how dark the reflections get (0 = not at all, 1 = black).",
                0, 1, () => MainWindow.MirrorShadeMax, v => MainWindow.MirrorShadeMax = v, "");
            AddSlider(panel, "With grey fade: blur sooner by",
                "With 'Fade to dark grey': the reflections turn blurry this many times sooner than without it.",
                1, 4, () => MainWindow.FadeToGreyMirrorSpeedUp, v => MainWindow.FadeToGreyMirrorSpeedUp = v, "×");

            AddHeading(panel, "Fade to grey");
            AddSlider(panel, "Grey starts at",
                "Where the grey begins, as a fraction of the way from the photo's edge to the screen's edge (0 = right at the photo).",
                0, 0.9, () => MainWindow.FadeGreyStart, v => MainWindow.FadeGreyStart = v, "of the way to the edge");

            AddHeading(panel, "Stretched edges");
            AddSlider(panel, "Blur growth", "How quickly the stretched edge blurs with distance from the photo: the blur radius is this fraction of the distance (times Blur strength).",
                0, 2, () => MainWindow.StretchBlurGrowth, v => MainWindow.StretchBlurGrowth = v, "× distance");

            AddHeading(panel, "Zoom blur");
            AddSlider(panel, "Brightness", "How bright the blurred background is (1 = as bright as the photo).",
                0.2, 1, () => MainWindow.ZoomBrightness, v => MainWindow.ZoomBrightness = v, "");
            AddSlider(panel, "Blur", "Blur radius, as a fraction of the screen's width (0.035 = 3.5%).",
                0.005, 0.1, () => MainWindow.ZoomBlurWidthFraction, v => MainWindow.ZoomBlurWidthFraction = v, "of width");
            AddSlider(panel, "Extra zoom", "How much the background is zoomed beyond covering the screen (1.15 = 15% more).",
                1, 1.6, () => MainWindow.ZoomScale, v => MainWindow.ZoomScale = v, "×");
            AddSlider(panel, "Edge blend width",
                "How far beyond the photo's edge a soft reflection of it reaches, blending it into the background (0 = a hard edge). The photo itself stays sharp.",
                0, 200, () => MainWindow.ZoomEdgeBlend, v => MainWindow.ZoomEdgeBlend = v, "px");
            AddSlider(panel, "Edge blend blur", "How blurred that reflection is, as a fraction of the blend width (0 = sharp).",
                0, 1, () => MainWindow.ZoomEdgeBlendBlur, v => MainWindow.ZoomEdgeBlendBlur = v, "");
            AddSlider(panel, "Shadow darkness", "How dark the drop shadow under the photo is (0 = no shadow).",
                0, 1, () => MainWindow.ZoomShadowOpacity, v => MainWindow.ZoomShadowOpacity = v, "");
            AddSlider(panel, "Shadow softness", "How soft (spread out) the drop shadow is, in pixels.",
                0, 100, () => MainWindow.ZoomShadowBlur, v => MainWindow.ZoomShadowBlur = v, "px");
            AddSlider(panel, "Shadow offset", "How far below the photo the shadow falls, in pixels.",
                0, 60, () => MainWindow.ZoomShadowDepth, v => MainWindow.ZoomShadowDepth = v, "px");
            AddSlider(panel, "Show when shape differs by more than",
                "Zoom blur is used only if the photo's shape differs from the screen's by more than this (0.15 = 15%); otherwise the photo is shown alone.",
                0, 0.6, () => MainWindow.ZoomMinShapeDifference, v => MainWindow.ZoomMinShapeDifference = v, "");

            AddHeading(panel, "Plain blurred copy");
            AddSlider(panel, "Blur radius", "Without mirrored edges: how blurry the copy of the photo behind it is, in pixels.",
                10, 200, () => MainWindow.PlainBlurRadius, v => MainWindow.PlainBlurRadius = v, "px");
            AddSlider(panel, "Blur radius with grey fade", "As above, when 'Fade to dark grey' is ticked.",
                10, 200, () => MainWindow.PlainBlurRadiusFadeToGrey, v => MainWindow.PlainBlurRadiusFadeToGrey = v, "px");
            AddSlider(panel, "Brightness", "Without mirrored edges: how bright the blurred copy is (1 = as bright as the photo).",
                0.1, 1, () => MainWindow.PlainBlurOpacity, v => MainWindow.PlainBlurOpacity = v, "");

            var reset = new Button
            {
                Content = "Reset", Padding = new Thickness(6, 3, 6, 3),
                ToolTip = "Put every slider back to the values this window started with (the screensaver's current defaults)"
            };
            reset.Click += (_, _) => ResetValues();
            var copy = new Button
            {
                Content = "Copy values", Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(6, 0, 0, 0),
                ToolTip = "Copy the values below to the clipboard, to paste back so they can become the screensaver's defaults"
            };
            copy.Click += (_, _) => Clipboard.SetText(ValuesSummary());
            var endButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 6) };
            endButtons.Children.Add(reset);
            endButtons.Children.Add(copy);
            panel.Children.Add(endButtons);
            this.ValuesText = new TextBlock { FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap };
            panel.Children.Add(this.ValuesText);

            var layout = new DockPanel();
            var controls = new ScrollViewer
            {
                Width = 360,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = panel
            };
            DockPanel.SetDock(controls, Dock.Left);
            layout.Children.Add(controls);
            layout.Children.Add(preview);
            this.Content = layout;

            Apply();
        }

        private CheckBox AddCheckBox(Panel panel, string text, bool isChecked, string toolTip)
        {
            var box = new CheckBox { Content = text, IsChecked = isChecked, Margin = new Thickness(0, 2, 0, 2), ToolTip = toolTip };
            box.Checked += (_, _) => Apply();
            box.Unchecked += (_, _) => Apply();
            panel.Children.Add(box);
            return box;
        }

        private RadioButton AddStyle(Panel panel, string text, bool isChecked, string toolTip)
        {
            var button = new RadioButton
            {
                Content = text, GroupName = "BlurStyle", IsChecked = isChecked, ToolTip = toolTip,
                Margin = new Thickness(18, 2, 0, 2)
            };
            button.Checked += (_, _) =>
            {
                Apply();
                RefreshSliders();   // the main sliders show the values of the style now in use
            };
            panel.Children.Add(button);
            return button;
        }

        // The style in use for the photo showing: the selected one, or with choose by aspect, the one chosen for this photo
        private bool IsZoomSelected => this.ZoomStyle?.IsChecked == true ||
            (this.ChooseStyle?.IsChecked == true && this.SlideShow?.TuneCurrentStyle == "Zoom");
        private bool IsStretchSelected => this.StretchStyle?.IsChecked == true;
        private bool IsMirroredSelected => this.MirroredStyle?.IsChecked == true ||
            (this.ChooseStyle?.IsChecked == true && this.SlideShow?.TuneCurrentStyle == "Mirror");

        private static void AddHeading(Panel panel, string text) =>
            panel.Children.Add(new TextBlock { Text = text, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 2) });

        private void AddSlider(Panel panel, string label, string toolTip, double min, double max, Func<double> get,
            Action<double> set, string units, bool wholeNumbers = false, Func<double>? start = null)
        {
            var text = new TextBlock { Margin = new Thickness(0, 6, 0, 0), ToolTip = toolTip };
            var slider = new Slider { Minimum = min, Maximum = max, Value = get(), ToolTip = toolTip + "  (Double-click to reset.)" };
            this.Sliders.Add((slider, get));
            // Double-click: back to the value the window started with
            double startingValue = get();
            start ??= () => startingValue;
            slider.PreviewMouseDoubleClick += (_, e) =>
            {
                slider.Value = start();
                e.Handled = true;
            };
            if (wholeNumbers)
            {
                slider.IsSnapToTickEnabled = true;
                slider.TickFrequency = 1;
            }
            void ShowValue() => text.Text = $"{label}: {Format(slider.Value)} {units}".TrimEnd();
            ShowValue();
            slider.ValueChanged += (_, e) =>
            {
                set(e.NewValue);
                ShowValue();
                // Redraw once the slider pauses, as a redraw takes a moment at full screen size
                this.ApplyTimer.Stop();
                this.ApplyTimer.Start();
            };
            panel.Children.Add(text);
            panel.Children.Add(slider);
        }

        // Redraws the preview's background with the checkboxes' options and the current values; the checkboxes are
        // also saved as the normal settings
        private void Apply()
        {
            bool blurred = this.BlurredBox.IsChecked == true;
            bool mirrored = this.MirroredStyle.IsChecked == true;
            bool zoom = this.ZoomStyle.IsChecked == true;
            bool fadeToGrey = this.FadeToGreyBox.IsChecked == true;
            this.Settings.BlurredBackground = blurred;
            this.Settings.MirroredBlur = mirrored;
            this.Settings.ZoomBlur = zoom;
            bool chooseByAspect = this.ChooseStyle.IsChecked == true;
            this.Settings.ChooseByAspect = chooseByAspect;
            bool stretch = this.StretchStyle.IsChecked == true;
            this.Settings.StretchEdges = stretch;
            this.Settings.FadeToGrey = fadeToGrey;
            this.SlideShow.TuneApply(blurred, mirrored, zoom, chooseByAspect, stretch, fadeToGrey);
            this.ValuesText.Text = ValuesSummary();
        }

        // The current values, as C# to paste into MainWindow.xaml.cs
        private static string ValuesSummary()
        {
            var (l0, l1, l2) = (MainWindow.MirrorBlurLevels[0], MainWindow.MirrorBlurLevels[1], MainWindow.MirrorBlurLevels[2]);
            var lines = new List<string>
            {
                $"Blurred copy:   Grey = {MainWindow.FadeGreyLevel}, BlurStrength = {Format(MainWindow.BlurStrength)}",
                $"Zoom blur:      Grey = {MainWindow.ZoomFadeGreyLevel}, BlurStrength = {Format(MainWindow.ZoomBlurStrength)}",
                $"Mirrored edges: Grey = {MainWindow.MirrorFadeGreyLevel}, BlurStrength = {Format(MainWindow.MirrorBlurStrength)}",
                $"Stretched edges: Grey = {MainWindow.StretchFadeGreyLevel}, BlurStrength = {Format(MainWindow.StretchBlurStrength)}, StretchBlurGrowth = {Format(MainWindow.StretchBlurGrowth)}",
                "",
                $"MirrorSharpFraction = {Format(MainWindow.MirrorSharpFraction)}",
                $"MirrorShadeFraction = {Format(MainWindow.MirrorShadeFraction)}",
                $"MirrorShadeMax = {Format(MainWindow.MirrorShadeMax)}",
                $"FadeGreyStart = {Format(MainWindow.FadeGreyStart)}",
                $"FadeToGreyMirrorSpeedUp = {Format(MainWindow.FadeToGreyMirrorSpeedUp)}",
                $"PlainBlurRadius = {Format(MainWindow.PlainBlurRadius)}",
                $"PlainBlurRadiusFadeToGrey = {Format(MainWindow.PlainBlurRadiusFadeToGrey)}",
                $"PlainBlurOpacity = {Format(MainWindow.PlainBlurOpacity)}",
                $"ZoomBrightness = {Format(MainWindow.ZoomBrightness)}",
                $"ZoomBlurWidthFraction = {Format(MainWindow.ZoomBlurWidthFraction)}",
                $"ZoomScale = {Format(MainWindow.ZoomScale)}",
                $"ZoomShadowOpacity = {Format(MainWindow.ZoomShadowOpacity)}",
                $"ZoomShadowBlur = {Format(MainWindow.ZoomShadowBlur)}",
                $"ZoomShadowDepth = {Format(MainWindow.ZoomShadowDepth)}",
                $"ZoomMinShapeDifference = {Format(MainWindow.ZoomMinShapeDifference)}",
                $"ZoomEdgeBlend = {Format(MainWindow.ZoomEdgeBlend)}",
                $"ZoomEdgeBlendBlur = {Format(MainWindow.ZoomEdgeBlendBlur)}",
                $"MirrorBlurLevels: ({Format(l0.BlurRadius)}, {Format(l0.FadeOut)}), ({Format(l1.BlurRadius)}, {Format(l1.FadeOut)}), ({Format(l2.BlurRadius)}, never)"
            };
            var text = new StringBuilder();
            foreach (string line in lines)
                text.AppendLine(line);
            return text.ToString();
        }

        // Reset: put the values back as they were when the window opened, and move the sliders to match
        private void ResetValues()
        {
            this.RestoreStartingValues();
            foreach ((Slider slider, Func<double> get) in this.Sliders)
                slider.Value = get();   // (its ValueChanged sets the same value again)
            this.ApplyTimer.Stop();
            Apply();
        }

        // Records the current tuning values, returning an action that restores them
        private static Action CaptureValues()
        {
            double sharp = MainWindow.MirrorSharpFraction, shadeFraction = MainWindow.MirrorShadeFraction, shadeMax = MainWindow.MirrorShadeMax;
            byte grey = MainWindow.FadeGreyLevel;
            double greyStart = MainWindow.FadeGreyStart, speedUp = MainWindow.FadeToGreyMirrorSpeedUp;
            double plainRadius = MainWindow.PlainBlurRadius, plainRadiusGrey = MainWindow.PlainBlurRadiusFadeToGrey;
            double plainOpacity = MainWindow.PlainBlurOpacity, strength = MainWindow.BlurStrength;
            double zoomBrightness = MainWindow.ZoomBrightness, zoomBlur = MainWindow.ZoomBlurWidthFraction, zoomScale = MainWindow.ZoomScale;
            double shadowOpacity = MainWindow.ZoomShadowOpacity, shadowBlur = MainWindow.ZoomShadowBlur, shadowDepth = MainWindow.ZoomShadowDepth;
            double zoomShapeDifference = MainWindow.ZoomMinShapeDifference;
            double edgeBlend = MainWindow.ZoomEdgeBlend, edgeBlendBlur = MainWindow.ZoomEdgeBlendBlur;
            byte zoomGrey = MainWindow.ZoomFadeGreyLevel, mirrorGrey = MainWindow.MirrorFadeGreyLevel, stretchGrey = MainWindow.StretchFadeGreyLevel;
            double stretchStrength = MainWindow.StretchBlurStrength, stretchGrowth = MainWindow.StretchBlurGrowth;
            double zoomStrength = MainWindow.ZoomBlurStrength, mirrorStrength = MainWindow.MirrorBlurStrength;
            var levels = ((double Shrink, double BlurRadius, double FadeOut)[])MainWindow.MirrorBlurLevels.Clone();
            return () =>
            {
                MainWindow.MirrorSharpFraction = sharp;
                MainWindow.MirrorShadeFraction = shadeFraction;
                MainWindow.MirrorShadeMax = shadeMax;
                MainWindow.FadeGreyLevel = grey;
                MainWindow.FadeGreyStart = greyStart;
                MainWindow.FadeToGreyMirrorSpeedUp = speedUp;
                MainWindow.PlainBlurRadius = plainRadius;
                MainWindow.PlainBlurRadiusFadeToGrey = plainRadiusGrey;
                MainWindow.PlainBlurOpacity = plainOpacity;
                MainWindow.BlurStrength = strength;
                MainWindow.ZoomBrightness = zoomBrightness;
                MainWindow.ZoomBlurWidthFraction = zoomBlur;
                MainWindow.ZoomScale = zoomScale;
                MainWindow.ZoomShadowOpacity = shadowOpacity;
                MainWindow.ZoomShadowBlur = shadowBlur;
                MainWindow.ZoomShadowDepth = shadowDepth;
                MainWindow.ZoomMinShapeDifference = zoomShapeDifference;
                MainWindow.ZoomEdgeBlend = edgeBlend;
                MainWindow.ZoomEdgeBlendBlur = edgeBlendBlur;
                MainWindow.ZoomFadeGreyLevel = zoomGrey;
                MainWindow.ZoomBlurStrength = zoomStrength;
                MainWindow.MirrorFadeGreyLevel = mirrorGrey;
                MainWindow.MirrorBlurStrength = mirrorStrength;
                MainWindow.StretchFadeGreyLevel = stretchGrey;
                MainWindow.StretchBlurStrength = stretchStrength;
                MainWindow.StretchBlurGrowth = stretchGrowth;
                Array.Copy(levels, MainWindow.MirrorBlurLevels, levels.Length);
            };
        }

        private void ShowPhoto(string path)
        {
            this.SlideShow.TuneShowPhoto(path);
            this.PhotoName.Text = path;
            Apply();
            RefreshSliders();   // with choose by aspect, this photo's style (and so the main sliders' values) may differ
        }

        // Moves every slider to its current value (the main sliders show the style in use)
        private void RefreshSliders()
        {
            foreach ((Slider slider, Func<double> get) in this.Sliders)
                slider.Value = get();
            this.ApplyTimer.Stop();
        }

        // Back: the photo shown before this one
        private void Back()
        {
            if (this.ShownIndex <= 0) return;
            this.ShownIndex--;
            ShowPhoto(this.Shown[this.ShownIndex]);
        }

        // Next portrait / landscape photo, looking for more when none are left
        private void Next(bool portrait)
        {
            Queue<string> pool = portrait ? this.Portraits : this.Landscapes;
            if (pool.Count == 0)
            {
                Mouse.OverrideCursor = Cursors.Wait;
                try { FindMore(portrait); }
                finally { Mouse.OverrideCursor = null; }
            }
            if (pool.Count == 0) return;
            string photo = pool.Dequeue();
            // Showing a new photo after going back drops the photos that were after it
            this.Shown.RemoveRange(this.ShownIndex + 1, this.Shown.Count - this.ShownIndex - 1);
            this.Shown.Add(photo);
            this.ShownIndex = this.Shown.Count - 1;
            ShowPhoto(photo);
        }

        // Finds up to 'wanted' more photos of the wanted shape (keeping any of the other shape met on the way),
        // checking photos picked at random from the slide show's media list (the one saved by its last scan; or,
        // without one, the first photos found in its folders)
        private void FindMore(bool portrait, int wanted = 15, int maxChecks = 400)
        {
            List<string> photos = MainWindow.ReadMediaListCache(this.Settings.PhotoFolder);
            if (photos.Count == 0)
            {
                foreach (string folder in this.Settings.PhotoFolders)
                {
                    if (!Directory.Exists(folder)) continue;
                    try
                    {
                        photos.AddRange(Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                            .Where(f => MainWindow.ImageExtensions.Contains(Path.GetExtension(f))).Take(5000));
                    }
                    catch
                    {
                        // An unreadable folder: use what was found
                    }
                }
            }
            photos = photos.Where(f => MainWindow.ImageExtensions.Contains(Path.GetExtension(f)) && !this.Checked.Contains(f)).ToList();

            int found = 0;
            for (int checks = 0; checks < maxChecks && found < wanted && photos.Count > 0; checks++)
            {
                int i = this.Random.Next(photos.Count);
                string candidate = photos[i];
                photos.RemoveAt(i);
                this.Checked.Add(candidate);
                bool? isPortrait = IsPortrait(candidate);
                if (isPortrait == true) this.Portraits.Enqueue(candidate);
                if (isPortrait == false) this.Landscapes.Enqueue(candidate);
                if (isPortrait == portrait) found++;
            }
        }

        // Whether a photo is portrait (true), landscape (false), or neither - square-ish or unreadable (null), as shown
        // (allowing for a JPEG's rotation flag). Reads only the file's header, not the whole image. HEIC files are
        // already reported upright by Windows' decoder.
        private static bool? IsPortrait(string path)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var decoder = BitmapDecoder.Create(stream,
                    BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
                BitmapFrame frame = decoder.Frames[0];
                int width = frame.PixelWidth;
                int height = frame.PixelHeight;
                const string orientationQuery = "/app1/ifd/{ushort=274}";
                if (frame.Metadata is BitmapMetadata metadata && metadata.ContainsQuery(orientationQuery) &&
                    metadata.GetQuery(orientationQuery) is ushort orientation && orientation >= 5 && orientation <= 8)
                {
                    (width, height) = (height, width);   // rotated a quarter turn
                }
                return height > width * 1.05 ? true : width > height * 1.05 ? false : null;
            }
            catch
            {
                return null;
            }
        }

        private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private string? ChoosePhoto()
        {
            string[] folders = this.Settings.PhotoFolders;
            var dialog = new OpenFileDialog
            {
                Title = "Choose a photo to tune the background with (a portrait photo shows it best)",
                Filter = "Photos|*.jpg;*.jpeg;*.heic;*.heif",
                InitialDirectory = folders.Length > 0 ? folders[0] : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}
