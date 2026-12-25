# Cat Link

A friend can play the game that's running on your PC. They see and hear it on their own PC, and their keyboard, mouse or controller works in your game.

1. Both of you download `Cat-Link.exe` from the [latest release](https://github.com/zenpositive/cat-link/releases/latest) and open it.
2. The one with the game picks it from the list, clicks Share and sends the invite to the other.
3. The other clicks Play and pastes the invite.
4. Cat Link then asks whether they may play or only watch.

Windows will warn about an unknown publisher, because the app isn't signed. Click **More info** and then **Run anyway**.

## Good to know

Your friend can only control the program you picked. You can also share the whole PC, but then they can use everything on it, your files and accounts too.

`Ctrl+Shift+F9` hands the controls to your friend and takes them back, so you don't have to leave the game for it.

The two PCs find each other through [VDO.Ninja](https://vdo.ninja). After that, picture, sound and controls go straight from one PC to the other, encrypted, and you don't have to open ports on your router. Some networks don't allow a direct connection. Then everything goes through VDO.Ninja's server and the delay gets longer. The app shows which of the two you have.

The password in the invite changes every time you share, so an old invite won't get anybody in.

You choose the quality, from 720p to 4K and from 30 fps to as many as your friend's screen can show. On a weak connection the picture gets softer, so the game doesn't start to stutter.

Both PCs need Windows 10 or 11 with Microsoft Edge. When there is a new version, an Update button shows up in the app.

## Building it yourself

Run `Build.bat`. It uses the C# compiler that comes with Windows.

If something doesn't work, open an [issue](https://github.com/zenpositive/cat-link/issues) and add the log from the app's menu.

The heading font is [Barlow](https://github.com/jpt/barlow), under the license in `src/OFL.txt`.
