using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Microsoft.WindowsAPICodePack.Dialogs;
// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract

namespace SlideShowScreenSaver
{
    /// <summary>
    /// Interaction logic for SettingsDialog.xaml
    /// </summary>
    public partial class SettingsDialog
    {
        private readonly Settings Settings;
        public SettingsDialog(Settings settings)
        {
            InitializeComponent();
            // Initialize the settings from the values in the registry
            this.Settings = settings;
            this.SliderTiming.Value = this.Settings.Timing;
            this.SliderDisplayFontSize.Value = this.Settings.DisplayFontSize;
            this.ShowSelectedFolders(this.Settings.PhotoFolders);

            this.CBShowFileName.IsChecked = this.Settings.ShowFileName;
            this.CBShowFileName.Checked += CBShowFileName_CheckChanged;
            this.CBShowFileName.Unchecked += CBShowFileName_CheckChanged;
             
            this.RBFile.IsChecked = this.Settings.DisplayByFileName;
            this.RBFile.Checked += this.RBFileNaming_CheckChanged;

            this.RBFolder.IsChecked = this.Settings.DisplayByFolderName;
            this.RBFolder.Checked += this.RBFileNaming_CheckChanged;

            this.RBFolderFile.IsChecked = this.Settings.DisplayByFolderFileName;
            this.RBFolderFile.Checked += this.RBFileNaming_CheckChanged;

            this.RBPath.IsChecked = this.Settings.DisplayByPath;
            this.RBPath.Checked += this.RBFileNaming_CheckChanged;

            this.SetRBVisibility(this.CBShowFileName.IsChecked == true);

            this.CBIncludeVideos.IsChecked = this.Settings.IncludeVideos;
            this.CBIncludeVideos.Checked   += CBVideoSettings_Changed;
            this.CBIncludeVideos.Unchecked += CBVideoSettings_Changed;

            this.CBClipVideos.IsChecked = this.Settings.ClipVideos;
            this.CBClipVideos.Checked   += CBVideoSettings_Changed;
            this.CBClipVideos.Unchecked += CBVideoSettings_Changed;

            this.SliderClipDuration.Value = this.Settings.ClipDuration;

            this.UpdateVideoControlsEnabled();

            this.CBKenBurns.IsChecked = this.Settings.KenBurns;
            this.CBKenBurns.Checked   += CBKenBurns_Changed;
            this.CBKenBurns.Unchecked += CBKenBurns_Changed;

            ShowBackgroundSettings();
            this.CBBlurredBackground.Checked   += CBBlurredBackground_Changed;
            this.CBBlurredBackground.Unchecked += CBBlurredBackground_Changed;
            this.RBBlurCopy.Checked     += RBBlurStyle_Checked;
            this.RBZoomBlur.Checked     += RBBlurStyle_Checked;
            this.RBMirroredBlur.Checked += RBBlurStyle_Checked;
            this.RBChooseByAspect.Checked += RBBlurStyle_Checked;
            this.RBStretchEdges.Checked += RBBlurStyle_Checked;

            this.CBFadeToGrey.Checked   += CBFadeToGrey_Changed;
            this.CBFadeToGrey.Unchecked += CBFadeToGrey_Changed;

            this.CBConfirmExit.IsChecked = this.Settings.ConfirmExit;
            this.CBConfirmExit.Checked   += CBConfirmExit_Changed;
            this.CBConfirmExit.Unchecked += CBConfirmExit_Changed;

            FillHelpLists();
        }

        // What it does and Shortcuts, from the text the slide show's help overlay also shows
        private void FillHelpLists()
        {
            foreach (string item in HelpText.WhatItDoes)
                this.ListWhatItDoes.ListItems.Add(new ListItem(new Paragraph(new Run(item))));
            foreach ((string keys, string action) in HelpText.Shortcuts)
            {
                var paragraph = new Paragraph();
                paragraph.Inlines.Add(new Bold(new Run(keys + ": ")));
                paragraph.Inlines.Add(new Run(action));
                this.ListShortcuts.ListItems.Add(new ListItem(paragraph));
            }
        }

        private void CBKenBurns_Changed(object sender, RoutedEventArgs e)
        {
            this.Settings.KenBurns = this.CBKenBurns.IsChecked == true;
        }

        private void CBBlurredBackground_Changed(object sender, RoutedEventArgs e)
        {
            if (this.ShowingBackgroundSettings) return;
            this.Settings.BlurredBackground = this.CBBlurredBackground.IsChecked == true;
            this.PanelBlurStyle.IsEnabled = this.CBBlurredBackground.IsChecked == true;
            this.CBFadeToGrey.IsEnabled = this.CBBlurredBackground.IsChecked == true;
        }

        // Shows the blurred background settings (at the start, and after the Advanced window, which can change them)
        private void ShowBackgroundSettings()
        {
            this.ShowingBackgroundSettings = true;   // so the controls' change handlers don't save half-set values
            try
            {
                this.CBBlurredBackground.IsChecked = this.Settings.BlurredBackground;
                // The style: choose by aspect, else stretched edges, else mirrored edges, else zoom blur, as in the slide show
                bool chooseByAspect = this.Settings.ChooseByAspect;
                bool stretch = !chooseByAspect && this.Settings.StretchEdges;
                bool mirrored = !chooseByAspect && !stretch && this.Settings.MirroredBlur;
                bool zoom = !chooseByAspect && !stretch && !mirrored && this.Settings.ZoomBlur;
                this.RBChooseByAspect.IsChecked = chooseByAspect;
                this.RBStretchEdges.IsChecked = stretch;
                this.RBMirroredBlur.IsChecked = mirrored;
                this.RBZoomBlur.IsChecked = zoom;
                this.RBBlurCopy.IsChecked = !chooseByAspect && !stretch && !mirrored && !zoom;
                this.PanelBlurStyle.IsEnabled = this.Settings.BlurredBackground;  // styles of the blurred background
                this.CBFadeToGrey.IsChecked = this.Settings.FadeToGrey;
                this.CBFadeToGrey.IsEnabled = this.Settings.BlurredBackground;   // a variant of the blurred background
            }
            finally
            {
                this.ShowingBackgroundSettings = false;
            }
        }
        private bool ShowingBackgroundSettings;

        // Advanced: the window for fine-tuning the backgrounds (with a preview), whose values are saved and used by the
        // screensaver; it can also change the style settings, so show them again afterwards
        private void ButtonAdvancedBackground_Click(object sender, RoutedEventArgs e)
        {
            var advanced = new TuneWindow(this.Settings, null, standalone: false) { Owner = this };
            advanced.ShowDialog();
            ShowBackgroundSettings();
        }

        private void CBFadeToGrey_Changed(object sender, RoutedEventArgs e)
        {
            if (this.ShowingBackgroundSettings) return;
            this.Settings.FadeToGrey = this.CBFadeToGrey.IsChecked == true;
        }

        private void RBBlurStyle_Checked(object sender, RoutedEventArgs e)
        {
            if (this.ShowingBackgroundSettings) return;
            this.Settings.MirroredBlur = this.RBMirroredBlur.IsChecked == true;
            this.Settings.ZoomBlur = this.RBZoomBlur.IsChecked == true;
            this.Settings.ChooseByAspect = this.RBChooseByAspect.IsChecked == true;
            this.Settings.StretchEdges = this.RBStretchEdges.IsChecked == true;
        }

        private void CBConfirmExit_Changed(object sender, RoutedEventArgs e)
        {
            this.Settings.ConfirmExit = this.CBConfirmExit.IsChecked == true;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            SliderTiming.ValueChanged += SliderTiming_ValueChanged;
            SliderDisplayFontSize.ValueChanged += SliderDisplayFontSize_ValueChanged;
            SliderClipDuration.ValueChanged += SliderClipDuration_ValueChanged;
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void SliderTiming_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (this.Settings != null)
            {
                this.Settings.Timing = Convert.ToInt32(e.NewValue);
            }
        }

        private void SliderDisplayFontSize_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (this.Settings != null)
            {
                this.Settings.DisplayFontSize = Convert.ToInt32(e.NewValue);
            }
        }
        
        private void ButtonSelectFolder_OnClick(object sender, RoutedEventArgs e)
        {
            // Open the dialog in the (first) currently selected folder
            string[] current = this.Settings.PhotoFolders;
            string initialFolder = current.Length > 0 ? current[0] : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (TryGetFoldersFromUserUsingOpenFileDialog("Select one or more folders with photos in them (Ctrl+click to select several)",
                initialFolder, out string[] paths))
            {
                this.Settings.PhotoFolders = paths;
                this.ShowSelectedFolders(paths);
            }
        }

        // Shows the selected folder's path, or "Multiple folders" when there are several;
        // either way the tooltip lists every folder, one per line
        private void ShowSelectedFolders(string[] folders)
        {
            this.TextBlockCurrentPath.Text = folders.Length > 1 ? "Multiple folders" : string.Join("", folders);
            this.TextBlockCurrentPath.ToolTip = folders.Length > 0 ? string.Join(Environment.NewLine, folders) : null;
        }

        // Prompt the user for one or more folders via an open file dialog.
        // Returns true and the selected paths if the user chose at least one folder.
        public static bool TryGetFoldersFromUserUsingOpenFileDialog(string title, string initialFolder, out string[] selectedFolderPaths)
        {
            selectedFolderPaths = Array.Empty<string>();
            using CommonOpenFileDialog folderSelectionDialog = new CommonOpenFileDialog()
            {
                Title = title,
                DefaultDirectory = initialFolder,
                IsFolderPicker = true,
                EnsurePathExists = false,
                Multiselect = true

            };
            folderSelectionDialog.InitialDirectory = folderSelectionDialog.DefaultDirectory;
            if (folderSelectionDialog.ShowDialog() == CommonFileDialogResult.Ok)
            {
                selectedFolderPaths = folderSelectionDialog.FileNames.ToArray();
                return selectedFolderPaths.Length > 0;
            }
            return false;
        }

        private void CBShowFileName_CheckChanged(object sender, RoutedEventArgs e)
        {
            this.Settings.ShowFileName = this.CBShowFileName.IsChecked == true;
            this.SetRBVisibility(this.CBShowFileName.IsChecked == true);
        }

        private void RBFileNaming_CheckChanged(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb)
            {
                switch (rb.Name)
                {
                    case "RBFile":
                        this.Settings.DisplayByFileName = true;
                        this.Settings.DisplayByFolderName = false;
                        this.Settings.DisplayByFolderFileName = false;
                        this.Settings.DisplayByPath = false;
                        break;
                    case "RBFolder":
                        this.Settings.DisplayByFileName = false;
                        this.Settings.DisplayByFolderName = true;
                        this.Settings.DisplayByFolderFileName = false;
                        this.Settings.DisplayByPath = false;
                        break;
                    case "RBFolderFile":
                        this.Settings.DisplayByFileName = false;
                        this.Settings.DisplayByFolderName = false;
                        this.Settings.DisplayByFolderFileName = true;
                        this.Settings.DisplayByPath = false;
                        break;
                    case "RBPath":
                        this.Settings.DisplayByFileName = false;
                        this.Settings.DisplayByFolderName = false;
                        this.Settings.DisplayByFolderFileName = false;
                        this.Settings.DisplayByPath = true;
                        break;
                }
            }
        }

        private void SliderClipDuration_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (this.Settings != null)
                this.Settings.ClipDuration = Convert.ToInt32(e.NewValue);
        }

        private void CBVideoSettings_Changed(object sender, RoutedEventArgs e)
        {
            this.Settings.IncludeVideos = this.CBIncludeVideos.IsChecked == true;
            this.Settings.ClipVideos    = this.CBClipVideos.IsChecked    == true;
            this.UpdateVideoControlsEnabled();
        }

        private void UpdateVideoControlsEnabled()
        {
            bool include = CBIncludeVideos.IsChecked == true;
            bool clip    = CBClipVideos.IsChecked    == true;
            CBClipVideos.IsEnabled       = include;
            PanelClipDuration.IsEnabled  = include && clip;
        }

        private void SetRBVisibility(bool enabled)
        {
            this.RBFile.IsEnabled = enabled;
            this.RBFolderFile.IsEnabled = enabled;
            this.RBPath.IsEnabled = enabled;
        }
    }
}
