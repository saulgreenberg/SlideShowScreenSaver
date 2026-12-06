using System;
using System.Windows;
using Microsoft.Win32;
// ReSharper disable UnusedMember.Global

namespace SlideShowScreenSaver
{
    /// 
    /// Save the state of various things in the Registry.
    /// 
    public class Settings : UserRegistrySettings
    {
        #region Public Properties - Settings that will be saved into the registry
        public const string RootKey = @"Software\Greenberg Consulting\SlideShowScreenSaver\1.0";

        public string TimingKey = "Timing"; 
        public int Timing
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetInteger(TimingKey, 3);
            } 
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(TimingKey, value);
            }
        }
        public string PhotoFolderKey = "PhotoFolder";
        public string PhotoFolder
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetString(PhotoFolderKey, Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(PhotoFolderKey, value);
            }
        }

        // The photo folders. PhotoFolder holds them separated by '|' (a character a Windows path can't contain),
        // so a single folder is stored exactly as before multiple folders were allowed.
        public const char PhotoFolderSeparator = '|';
        public string[] PhotoFolders
        {
            get => this.PhotoFolder.Split(PhotoFolderSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            set => this.PhotoFolder = string.Join(PhotoFolderSeparator, value);
        }

        public string ShowFileNameKey = "ShowFileName";
        public bool ShowFileName
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(ShowFileNameKey,true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(ShowFileNameKey, value);
            }
        }

        public string DisplayByFileNameKey = "DisplayByFileNameKey";
        public bool DisplayByFileName
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(DisplayByFileNameKey, true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(DisplayByFileNameKey, value);
            }
        }

        public string DisplayByFolderNameKey = "DisplayByFolderNameKey";
        public bool DisplayByFolderName
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(DisplayByFolderNameKey, true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(DisplayByFolderNameKey, value);
            }
        }

        public string DisplayByFolderFileNameKey = "DisplayByFolderFileNameKey";
        public bool DisplayByFolderFileName
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(DisplayByFolderFileNameKey, true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(DisplayByFolderFileNameKey, value);
            }
        }

        public string DisplayByPathKey = "DisplayByPathKey";
        public bool DisplayByPath
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(DisplayByPathKey, true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(DisplayByPathKey, value);
            }
        }

        public string DisplayFontSizeKey = "DisplayFontSize";
        public int DisplayFontSize
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetInteger(DisplayFontSizeKey, 26);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(DisplayFontSizeKey, value);
            }
        }

        public string IncludeVideosKey = "IncludeVideos";
        public bool IncludeVideos
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(IncludeVideosKey, true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(IncludeVideosKey, value);
            }
        }

        public string ClipVideosKey = "ClipVideos";
        public bool ClipVideos
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(ClipVideosKey, true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(ClipVideosKey, value);
            }
        }

        public string ClipDurationKey = "ClipDuration";
        public int ClipDuration
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetInteger(ClipDurationKey, this.Timing);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(ClipDurationKey, value);
            }
        }

        // When true, the first non-shortcut key or mouse press only beeps and shows a notice;
        // pressing the same key or button again within a few seconds exits
        public string ConfirmExitKey = "ConfirmExit";
        public bool ConfirmExit
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(ConfirmExitKey, true);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(ConfirmExitKey, value);
            }
        }

        // When true, photos (not videos) slowly zoom and pan while shown (the Ken Burns effect)
        public string KenBurnsKey = "KenBurns";
        public bool KenBurns
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(KenBurnsKey, false);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(KenBurnsKey, value);
            }
        }

        // When true, the empty space around a photo is filled with a blurred, enlarged copy of it
        public string BlurredBackgroundKey = "BlurredBackground";
        public bool BlurredBackground
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(BlurredBackgroundKey, true);   // on by default: zoom blur with fade to grey
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(BlurredBackgroundKey, value);
            }
        }

        // Used only with BlurredBackground: a stronger blur that fades to dark grey toward the screen's edges,
        // so reflections (mirrored mode) and blurred copies are less noticeable in wide empty areas
        public string FadeToGreyKey = "FadeToGrey";
        public bool FadeToGrey
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(FadeToGreyKey, true);   // on by default: zoom blur with fade to grey
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(FadeToGreyKey, value);
            }
        }

        // Used only with BlurredBackground (and when MirroredBlur is off): the "zoom blur" style - a zoomed-in, heavily
        // blurred, darkened copy of the photo covering the screen, with a drop shadow under the sharp photo
        public string ZoomBlurKey = "ZoomBlur";
        public bool ZoomBlur
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(ZoomBlurKey, true);   // on by default: zoom blur with fade to grey
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(ZoomBlurKey, value);
            }
        }

        // Used only with BlurredBackground: the style is chosen for each photo by its shape and the screen's. On a
        // landscape screen, a landscape photo with space at its sides gets mirrored edges; a portrait photo, or a landscape
        // photo with space above and below, gets zoom blur. Overrides MirroredBlur and ZoomBlur.
        public string ChooseByAspectKey = "ChooseByAspect";
        public bool ChooseByAspect
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(ChooseByAspectKey, true);   // on by default
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(ChooseByAspectKey, value);
            }
        }

        // The blurred backgrounds' adjusted values from the Advanced window, as "name=value;..." (see BackgroundTuning);
        // empty means the original defaults
        public string BackgroundTuningKey = "BackgroundTuning";
        public string BackgroundTuning
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetString(BackgroundTuningKey, string.Empty);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(BackgroundTuningKey, value);
            }
        }

        // Used only with BlurredBackground (and not ChooseByAspect): the photo's edge pixels are stretched
        // out to the screen's edge, increasingly blurred and fading to grey. Overrides MirroredBlur and ZoomBlur.
        public string StretchEdgesKey = "StretchEdges";
        public bool StretchEdges
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(StretchEdgesKey, false);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(StretchEdgesKey, value);
            }
        }

        // Used only with BlurredBackground: instead of a blurred copy, the photo is mirrored at its
        // edges into the empty space, sharp at the edge and quickly blurring, so there's no visible seam
        public string MirroredBlurKey = "MirroredBlur";
        public bool MirroredBlur
        {
            get
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                return registryKey.GetBoolean(MirroredBlurKey, false);
            }
            set
            {
                using RegistryKey registryKey = this.OpenRegistryKey();
                registryKey.Write(MirroredBlurKey, value);
            }
        }
        #endregion

        #region Constructors
        public Settings() : this(RootKey)
        {
        }

        internal Settings(string registryKey)
            : base(registryKey)
        {
            this.ReadSettingsFromRegistry();
        }
        #endregion

        #region Read from registry
        /// <summary>
        /// Read all standard settings from registry
        /// </summary>
        public void ReadSettingsFromRegistry()
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            this.Timing = registryKey.GetInteger(TimingKey, 3);
        }

        /// <summary>
        /// Check if a particular registry key exists
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        public bool IsRegistryKeyExists(string key)
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            return !string.IsNullOrEmpty(registryKey.GetString(key, string.Empty));
        }

        /// <summary>
        /// Get a single registry entry
        /// </summary>
        public string GetFromRegistry(string key)
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            return registryKey.GetString(key, string.Empty);
        }
        #endregion

        #region Write to registry
        /// <summary>
        /// Write all settings to registry
        /// </summary>
        public void WriteSettingsToRegistry()
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            registryKey.Write(TimingKey, this.Timing);
        }

        /// <summary>
        /// Write a single registry entry, which will eventually convert its type to a string as needed
        /// </summary>
        /// <param name="key"></param>
        /// <param name="value"></param>
        public void WriteToRegistry(string key, string value)
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            registryKey.Write(key, value);
        }

        // ReSharper disable once UnusedMember.Global
        public void WriteToRegistry(string key, double value)
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            registryKey.Write(key, value);
        }

        public void WriteToRegistry(string key, Rect value)
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            registryKey.Write(key, value);
        }

        public void WriteToRegistry(string key, bool value)
        {
            using RegistryKey registryKey = this.OpenRegistryKey();
            registryKey.Write(key, value);
        }
        #endregion
    }
}
