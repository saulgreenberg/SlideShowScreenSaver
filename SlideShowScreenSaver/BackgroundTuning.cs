using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SlideShowScreenSaver
{
    /// <summary>
    /// The blurred backgrounds' adjustable values (the tuning sliders in the Advanced window): saving them in the
    /// settings, loading them at startup, and the original defaults (the values in MainWindow.xaml.cs) for Reset.
    /// </summary>
    internal static class BackgroundTuning
    {
        // Each value: its name in the saved settings, and how to read and set it
        private static readonly (string Name, Func<double> Get, Action<double> Set)[] Values =
        {
            (nameof(MainWindow.MirrorSharpFraction), () => MainWindow.MirrorSharpFraction, v => MainWindow.MirrorSharpFraction = v),
            (nameof(MainWindow.MirrorShadeFraction), () => MainWindow.MirrorShadeFraction, v => MainWindow.MirrorShadeFraction = v),
            (nameof(MainWindow.MirrorShadeMax), () => MainWindow.MirrorShadeMax, v => MainWindow.MirrorShadeMax = v),
            (nameof(MainWindow.FadeGreyLevel), () => MainWindow.FadeGreyLevel, v => MainWindow.FadeGreyLevel = ToByte(v)),
            (nameof(MainWindow.FadeGreyStart), () => MainWindow.FadeGreyStart, v => MainWindow.FadeGreyStart = v),
            (nameof(MainWindow.FadeToGreyMirrorSpeedUp), () => MainWindow.FadeToGreyMirrorSpeedUp, v => MainWindow.FadeToGreyMirrorSpeedUp = v),
            (nameof(MainWindow.PlainBlurRadius), () => MainWindow.PlainBlurRadius, v => MainWindow.PlainBlurRadius = v),
            (nameof(MainWindow.PlainBlurRadiusFadeToGrey), () => MainWindow.PlainBlurRadiusFadeToGrey, v => MainWindow.PlainBlurRadiusFadeToGrey = v),
            (nameof(MainWindow.PlainBlurOpacity), () => MainWindow.PlainBlurOpacity, v => MainWindow.PlainBlurOpacity = v),
            (nameof(MainWindow.BlurStrength), () => MainWindow.BlurStrength, v => MainWindow.BlurStrength = v),
            (nameof(MainWindow.ZoomBrightness), () => MainWindow.ZoomBrightness, v => MainWindow.ZoomBrightness = v),
            (nameof(MainWindow.ZoomBlurWidthFraction), () => MainWindow.ZoomBlurWidthFraction, v => MainWindow.ZoomBlurWidthFraction = v),
            (nameof(MainWindow.ZoomScale), () => MainWindow.ZoomScale, v => MainWindow.ZoomScale = v),
            (nameof(MainWindow.ZoomShadowOpacity), () => MainWindow.ZoomShadowOpacity, v => MainWindow.ZoomShadowOpacity = v),
            (nameof(MainWindow.ZoomShadowBlur), () => MainWindow.ZoomShadowBlur, v => MainWindow.ZoomShadowBlur = v),
            (nameof(MainWindow.ZoomShadowDepth), () => MainWindow.ZoomShadowDepth, v => MainWindow.ZoomShadowDepth = v),
            (nameof(MainWindow.ZoomMinShapeDifference), () => MainWindow.ZoomMinShapeDifference, v => MainWindow.ZoomMinShapeDifference = v),
            (nameof(MainWindow.ZoomEdgeBlend), () => MainWindow.ZoomEdgeBlend, v => MainWindow.ZoomEdgeBlend = v),
            (nameof(MainWindow.ZoomEdgeBlendBlur), () => MainWindow.ZoomEdgeBlendBlur, v => MainWindow.ZoomEdgeBlendBlur = v),
            (nameof(MainWindow.ZoomFadeGreyLevel), () => MainWindow.ZoomFadeGreyLevel, v => MainWindow.ZoomFadeGreyLevel = ToByte(v)),
            (nameof(MainWindow.ZoomBlurStrength), () => MainWindow.ZoomBlurStrength, v => MainWindow.ZoomBlurStrength = v),
            (nameof(MainWindow.MirrorFadeGreyLevel), () => MainWindow.MirrorFadeGreyLevel, v => MainWindow.MirrorFadeGreyLevel = ToByte(v)),
            (nameof(MainWindow.MirrorBlurStrength), () => MainWindow.MirrorBlurStrength, v => MainWindow.MirrorBlurStrength = v),
            (nameof(MainWindow.StretchFadeGreyLevel), () => MainWindow.StretchFadeGreyLevel, v => MainWindow.StretchFadeGreyLevel = ToByte(v)),
            (nameof(MainWindow.StretchBlurStrength), () => MainWindow.StretchBlurStrength, v => MainWindow.StretchBlurStrength = v),
            (nameof(MainWindow.StretchBlurGrowth), () => MainWindow.StretchBlurGrowth, v => MainWindow.StretchBlurGrowth = v),
            ("MirrorBlurLevel0Radius", () => MainWindow.MirrorBlurLevels[0].BlurRadius, v => MainWindow.MirrorBlurLevels[0].BlurRadius = v),
            ("MirrorBlurLevel0FadeOut", () => MainWindow.MirrorBlurLevels[0].FadeOut, v => MainWindow.MirrorBlurLevels[0].FadeOut = v),
            ("MirrorBlurLevel1Radius", () => MainWindow.MirrorBlurLevels[1].BlurRadius, v => MainWindow.MirrorBlurLevels[1].BlurRadius = v),
            ("MirrorBlurLevel1FadeOut", () => MainWindow.MirrorBlurLevels[1].FadeOut, v => MainWindow.MirrorBlurLevels[1].FadeOut = v),
            ("MirrorBlurLevel2Radius", () => MainWindow.MirrorBlurLevels[2].BlurRadius, v => MainWindow.MirrorBlurLevels[2].BlurRadius = v),
        };

        private static Dictionary<string, double>? OriginalDefaults;

        private static byte ToByte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 255));

        // Call once at startup, before Load: remembers the values in the code as the original defaults
        internal static void CaptureOriginalDefaults() => OriginalDefaults ??= Current();

        // The current values, by name
        internal static Dictionary<string, double> Current() => Values.ToDictionary(v => v.Name, v => v.Get());

        // Sets the values given (by name); others are left as they are
        internal static void Set(Dictionary<string, double> values)
        {
            foreach (var (name, _, set) in Values)
            {
                if (values.TryGetValue(name, out double value) && double.IsFinite(value))
                    set(value);
            }
        }

        // Reset: back to the original defaults
        internal static void RestoreOriginalDefaults()
        {
            if (OriginalDefaults != null)
                Set(OriginalDefaults);
        }

        // The original default of whatever 'get' reads (as it would read with the original defaults in place)
        internal static double OriginalDefault(Func<double> get)
        {
            if (OriginalDefaults == null) return get();
            Dictionary<string, double> now = Current();
            Set(OriginalDefaults);
            double value = get();
            Set(now);
            return value;
        }

        // Loads the saved values (if any) from the settings, as "name=value;name=value;..."
        internal static void Load(Settings settings)
        {
            var saved = new Dictionary<string, double>();
            foreach (string pair in settings.BackgroundTuning.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = pair.Split('=', 2);
                if (parts.Length == 2 &&
                    double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    saved[parts[0].Trim()] = value;
            }
            Set(saved);
        }

        // Saves the current values in the settings
        internal static void Save(Settings settings)
        {
            settings.BackgroundTuning = string.Join(";",
                Current().Select(v => v.Key + "=" + v.Value.ToString("R", CultureInfo.InvariantCulture)));
        }
    }
}
