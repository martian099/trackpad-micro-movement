<p align="center"><img src="icon/icon.png" alt="MicroTouchpad icon" width="112"></p>

# MicroTouchpad: fix a Windows touchpad that ignores small movements

Make your Windows laptop's touchpad (trackpad) respond to tiny, slow finger movements. MicroTouchpad
is a free, open-source tray app for Windows 11 and Windows 10 precision touchpads. It fixes the cursor
that won't move a few pixels and then jumps. No driver, no admin rights.

## Sounds familiar?

People describe this problem in many ways:

- "My touchpad doesn't register small movements."
- "The cursor won't move a pixel or two, then suddenly jumps."
- "My trackpad feels like it has a dead zone, or feels sticky when I move slowly."
- "I can't place the text cursor or select text precisely with the touchpad."
- "Fine cursor control is much worse than on my old laptop or a MacBook."

If any of these sound like your laptop, read on.

## Why this exists

On many Windows laptops, the cursor ignores very small, slow movements. You rest your finger on the
touchpad and roll it slightly to nudge the cursor a few pixels. Nothing happens. You push a little
further, and the cursor suddenly jumps past where you wanted it.

That makes precise work frustrating:

- placing the text cursor between two letters
- selecting exactly the right word or character
- grabbing the edge of a window to resize it
- hitting small buttons, checkboxes and close icons
- nudging something by a few pixels in a drawing, photo or design app

**It is usually not your touchpad.** On a Dell XPS 13, the touchpad hardware was measured reporting
finger movement in steps of 0.03 mm, far finer than needed. But Windows threw the slow movements
away before they reached the cursor:

- When the finger moved slower than about 1 mm per second, the cursor moved only about 1 time in 10.
- After the finger landed or paused, the cursor stayed frozen until the finger had moved about
  0.7–1 mm.

Making the cursor faster, or changing the acceleration curve, does not help. The movement is dropped
before those settings apply. Windows has no setting for it: "Touchpad sensitivity" and "Enhance
pointer precision" control other things.

Not every laptop has this problem. Some touchpads (a Microsoft Surface Pro 11, in our tests) pick up
tiny movements fine. It depends on the touchpad. The check below tells you whether yours is affected.

## Do I have this problem? (a 2-minute check)

1. Open Notepad and type a line of text. Any page with small text will do.
2. Optional: turn on Magnifier (press **Windows key + plus**) so you can see single pixels. Press
   **Windows key + Esc** to turn it off again.
3. Move the mouse pointer so its tip just touches the edge of a letter.
4. Rest one finger on the touchpad and hold it still for a second.
5. Now creep your finger very slowly, less than 1 mm (about the thickness of a credit card), over a
   second or two. Rolling your fingertip slightly works well.
6. Watch the pointer.

- **No problem:** the pointer creeps along with your finger, a pixel or two at a time.
- **You have the problem:** the pointer does not move at all, and then jumps once you have moved
  further.

A second check: rest your finger, pause, then draw tiny, slow circles about 1 mm wide with your
fingertip. If the pointer stays frozen while your finger is clearly moving, you have the problem.
For comparison, draw big circles: those always work.

## What this app does

It is a small app that sits in the system tray (next to the clock). It reads the raw data from your
touchpad, which is the same data Windows receives. When your finger is moving slowly and Windows is
not moving the pointer, the app moves the pointer itself, by the amount your finger moved. As soon as
you move faster, Windows takes over as normal.

Fast movements, scrolling and gestures are unchanged. The app only fills in what Windows drops.

It also protects your clicks:

- **Taps:** it waits a moment after your finger lands, and undoes its movement if the touch was a quick tap.
- **Clicks:** when you press the touchpad to click, it undoes any movement it added in the last quarter
  of a second. Pressing down makes your finger roll slightly, and this keeps the click where you aimed.
- **Two fingers:** it ignores scrolling and other multi-finger gestures.

It does **not** install a driver, need administrator rights, change any Windows setting, connect to
the internet, or collect any data.

## Install

1. Download the file for your laptop from the [Releases page](../../releases/latest):
   - **MicroTouchpad-x64.exe** for Intel and AMD laptops (most laptops)
   - **MicroTouchpad-arm64.exe** for ARM laptops (Snapdragon, for example a Surface Pro 11)

   Not sure which you have? Open Settings → System → About and look at **System type**.
2. Put it somewhere permanent, for example a folder in Documents. If you turn on "Start with Windows",
   Windows starts it from wherever it is.
3. Double-click it. Windows will probably say **"Windows protected your PC"**, because the app is not
   signed with a paid certificate. Click **More info**, then **Run anyway**.
4. A small icon appears in the system tray. If you don't see it, click the **^** arrow next to the
   clock.

You need:

- **Windows 10 or 11** with a **precision touchpad**. Most laptops from the last several years have one.
  To check, open Settings → Bluetooth & devices → Touchpad. If it says "Your PC has a precision
  touchpad", you're fine.
- **.NET Framework 4.8**, which is already built into Windows 10 (version 1903 and later) and Windows 11.

Both downloads run natively on their type of laptop.

## Using it

Right-click the tray icon for the menu. The icon is blue when the app is on and gray when it is off.

- **Enabled**: turn the app on or off. Switching it off and on is the easiest way to feel the difference.
- **Strength (pixels per mm)**: how far the pointer moves for each millimetre of slow finger movement.
  **20** is the default. Choose higher if tiny movements still feel too small, lower if they feel jumpy.
  **100** is deliberately exaggerated, so you can clearly feel the app working. It is not meant for
  daily use.
- **Works below finger speed (mm per second)**: how slowly your finger must move for the app to help.
  **4** is the default. Choose higher if the pointer still sticks when you move a little faster, lower
  if you want the app to act only on the very slowest movements.
- **Start with Windows**: start the app automatically when you sign in.
- **Exit**.

Settings are saved for your Windows user account and kept between restarts.

## Battery and performance

- **CPU:** negligible. The app only works while your finger is on the touchpad, and Windows already
  has the processor awake at those moments to move the pointer. With your finger off the touchpad, it does nothing.
- **Memory:** about 5–8 MB, as shown in Task Manager.

The battery impact is negligible.

## Uninstall

1. Right-click the tray icon and untick **Start with Windows**.
2. Click **Exit**.
3. Delete the .exe file.

Optional: the settings live in the registry at `HKEY_CURRENT_USER\Software\MicroTouchpad`. You can
delete that key too.

## Limitations

- Tested on a Dell XPS 13 (Goodix touchpad). It is written to work with any precision touchpad, but
  other laptops have not been tested yet. Please open an issue to say how it went on yours.
- Games and apps that read raw mouse input see only Windows' own movement, not the app's extra
  movement. For normal desktop use, this makes no difference.

## Build it yourself

The app is a single C# file. Windows includes the compiler you need:

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /out:MicroTouchpad.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /win32icon:icon\icon.ico /resource:icon\icon.ico,icon.ico /resource:icon\icon-off.ico,icon-off.ico MicroTouchpad.cs
```

The icons in `icon\` are generated by `icon\Make-Icon.ps1`.

## How it works

For those curious about the details:

- It registers for the touchpad's raw input (HID usage page 0x0D, usage 0x05) with Windows' Raw Input
  API. This works for a normal user, without a driver.
- For each touchpad report (about 145 per second while a finger is down), it reads the first finger's
  position and the button state, and converts the position to millimetres using the touchpad's
  reported size.
- It acts only when exactly one finger is down, the finger is moving slower than the chosen speed
  (4 mm/s by default), the touch is older than 60 ms, no button is pressed or was released in the last
  150 ms, and Windows has not moved the pointer in the last 30 ms. Then it moves the pointer by finger
  distance × strength, keeping the fractions of a pixel for the next report.
- It remembers the movements it added in the last 250 ms, and reverses them when you click or quickly tap.

## License

[MIT](LICENSE)
