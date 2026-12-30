**SlideShowScreenSaver Description**
=======

Benefits of using this Windows-based slide show screen saver:
- It plays a slide show of photos (JPEG and HEIC) and video files, randomly selected from one or more folders (and their sub-folders) of your choice.
- It works even if there are an extremely large number of images or videos (tested with >100,000 files)
- It has a settings dialog that allows you to control essential features
- It is free
- It is a code-signed application (security)
- You can ask the developer for new features by submitting a Github issue
- As it is open source, other developers can examine, modify, and even fork the C#/WPF code
- It is easy to download and install (see Installation instructions below)

When the slide show is running:
- images and videos are switched after a user-selected duration (in settings)
- videos are muted and played for only a user-selected duration, which means it works well with long video files
- users can skip forwards/backwards using the arrow keys
- user-selected metadata fields are displayed (e.g., folder and/or file name) discreetly
- optionally, photos slowly zoom and pan (the Ken Burns effect)
- the empty space around a photo (e.g., at the sides of a portrait photo on a landscape screen) is filled with a blurred background that fades to dark grey at the screen's edges (both can be turned off)

When the slide show is paused (space bar):
- users can skip forwards/backwards using the arrow keys
- video controls appear and the video control is unmuted, allowing you full control over the video

- Settings options include:
     - choose one or more folders containing your desired images/videos (default is your Pictures folder). To choose several, Ctrl+click them in the folder picker; they must be in the same location.
     - choose the length of time to display each image/video
     - whether photos should slowly zoom and pan (Ken Burns effect)
     - whether the empty space around a photo should be filled with a blurred background (on by default), and in which style:
          - **Choose by aspect** (default): picks a style for each photo by its shape. On a landscape screen, landscape photos with space at their sides get mirrored edges; portrait photos, and landscape photos with space above and below (such as panoramas), get zoom blur.
          - **Zoom blur**: a zoomed-in, heavily blurred and darkened copy of the photo covering the screen, with the photo's edges softly blended into it.
          - **Mirrored edges**: the photo is mirrored at its edges, sharp right at the edge and increasingly blurred further out, so there's no visible seam.
          - **Stretched edges**: the photo's edge pixels are stretched straight out to the edge of the screen, blurred more the further out, so the space takes on the colours along the photo's edge.
          - **Blurred copy**: a blurred, dimmed copy of the photo behind it.
     - whether the blurred background should fade to dark grey toward the edges of the screen (on by default)
     - **Advanced…**: fine-tune each style's look (its grey, blur strength and more) with sliders, on a full-screen preview of your own photos. Changes are saved and used by the screen saver; Reset (or double-clicking a slider) returns to the original defaults.
     - choose whether the slide show should include videos
     - set a duration for limiting video playback length (optional)
     - whether or not to show the image file / folder name, and if so whether some or all of the file path should be included.
     - whether to require a 2nd click or key press within 4 seconds to exit the slide show

**Shortcuts**
=======
- Spacebar: pause / resume the slide show (a paused show will auto-resume after 1 minute)
- Left/Right arrow: move to the previous/next slide
- End or E: after going back, jump to the newest slide
- M: toggle playing more images (randomly) from the currently displayed image's folder only
- B: turn the blurred background on / off
- K: turn the Ken Burns effect (slow zoom and pan) on / off
- ? or H: show what the slide show does and its shortcut keys for 10 seconds, pausing the show; any key hides it
- ESC: exit the screen saver immediately
- Any other key or mouse press: exit the screen saver (press twice if that setting is on).
- When paused, video controls will appear atop a video allowing you to play and do other video operations.
    - video controls include play/pause, frame forward/backwards, mute/unmute, volume control, auto-repeat and others

**Installation instructions**
=======

1. Download the latest release:
    a. Click **SlideShowScreenSaver (latest)** in the **Releases** area on the right panel of the Github window,
    b. Click the zip file **SlideShowScreenSaver-<version>.zip**
    c. Unzip it.
2. Move the unzipped folder to a location of your choosing, and open the folder. You will see a large number of files - that is because we include Microsoft's .Net with the program to make it completely self-contained.
3. Find the file **SlideShowScreenSaver.scr**
4. **Right click on SlideShowScreenSaver.scr** and choose **Install**.
5. The Windows screensaver settings panel should appear. Click **Settings** to point it to the folder(s) (and sub-folders) containing your image and video files.

Notes:
- HEIC photos (e.g., from iPhones) are shown using Windows' own HEIF Image Extension, which is included with most Windows 11 PCs (it is also free from the Microsoft Store). If it isn't installed, HEIC photos are skipped.
- If you are updating from an earlier version, delete or replace the old folder, so Windows doesn't run the old copy.

**Programming notes if rebuilding from source**
=======
- Uses C#, WPF and built atop of .Net using Visual Studio 2026.
- To update RequiredDlls in future (e.g. when FFME or FFMEVideoPlayerControlLib is updated): rebuild FFMEVideoPlayerControlLib, then copy the new DLLs into RequiredDlls manually.
- Note that code-signing is only included in the pre-built version
- Thanks to various others who provided online examples of how to code a screensaver. I used and modified bits of their code to create this screensaver.
- Thanks to Claude, which was used in later versions to include videos and other features in the SlideShowScreenSaver

**Creator**
=======
Saul Greenberg
saul@ucalgary.ca
