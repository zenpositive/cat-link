# Cat Link

Lets a friend play a game on your PC from theirs, over the internet. You pick the program, send an invite and let them in.

- They control only the program you picked. Sharing the whole PC is possible too, and it warns you first.
- No open ports, no account and nothing to install. [VDO.Ninja](https://vdo.ninja) introduces the two PCs, then picture, sound and controls go straight between them. If your networks refuse a direct line, VDO.Ninja's relay passes everything on, which adds delay.
- An invite doesn't let anyone in by itself. You see who's asking and choose play, watch or no. Everything between the PCs is encrypted, and every share gets a new password.
- Keyboard, mouse and controller work. Ctrl+Shift+F9 switches who plays without leaving the game.
- 720p to 4K at 30, 60, 120 or unlimited fps, built for low delay.
- Updates when you click Update, and only if the download matches its published SHA-256.

## Get it

1. You both download the app from the [latest release](https://github.com/zenpositive/cat-link/releases/latest) and open it.
2. You pick the game, share it and send the invite.
3. Your friend chooses Play and pastes it.

Windows warns about an unknown publisher because the app isn't signed. Choose More info, then Run anyway.

Needs Windows 10 or 11 with Microsoft Edge. To build it yourself, run `Build.bat`, which uses the C# compiler that is part of Windows. Report problems in [Issues](https://github.com/zenpositive/cat-link/issues) with the log from the app's menu.

The heading font is [Barlow](https://github.com/jpt/barlow), under the license in `src/OFL.txt`.
