namespace SlideShowScreenSaver
{
    // The help text shown both in the Settings dialog (What it does, Shortcuts) and in the slide show's help overlay
    // (? or H), kept in one place so the two always match
    public static class HelpText
    {
        public static readonly string[] WhatItDoes =
        {
            "Plays a slide show of photos (JPEG, HEIC) and videos, randomly selected from one or more folders and their sub-folders.",
            "Photos cross-dissolve from one to the next.",
            "Under Slide show timing in the settings, you can set how long each slide is shown, " +
            "add a slow zoom and pan (Ken Burns), and fill the empty space around a photo with a blurred background in one of several styles, " +
            "which Advanced… lets you fine-tune.",
            "Works over large numbers of images (e.g., many thousands)."
        };

        public static readonly (string Keys, string Action)[] Shortcuts =
        {
            ("Spacebar", "pause / resume the slide show"),
            ("Left/Right arrow", "move to the previous/next slide"),
            ("End or E", "after going back, jump to the newest slide"),
            ("M", "play only the current photo's folder / return to all"),
            ("B", "turn the blurred background on / off"),
            ("K", "turn the Ken Burns effect on / off"),
            ("? or H", "show this help for 10 seconds (any key hides it)"),
            ("Any other key or mouse press", "exit the screen saver (press it twice if Confirm before exiting is on)"),
            ("Esc", "exit immediately")
        };
    }
}
