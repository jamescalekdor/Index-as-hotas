# Index Flight Stick

A Windows tray app that reads Valve Index controllers through SteamVR and feeds one virtual DirectInput joystick. Games see an ordinary joystick. This app keeps a single mapping, not a profile per game. You still assign that joystick once inside a game, the same way you would a real HOTAS.

One controller is the stick. A second controller adds the throttle. One base station is enough: SteamVR tracks the controller, including rotation-only tracking, and this app never talks to a lighthouse itself.

## Install

1. Start Steam, then start SteamVR. Leave it running.
2. Install the signed vJoy 2.2.2.0 driver. The installer is already at `redist\vJoySetup_v2.2.2.0_Win10_Win11.exe` (SHA-256 `EF569A3105CD301B89580F18F60C66B339E95296ACF2C0DFCAF4B4BBF8AB68FE`). The same file is the BrunnerInnovation release: https://github.com/BrunnerInnovation/vJoy/releases/tag/v2.2.2.0
   - Double-click the installer.
   - If Windows says it protected your PC, click **More info**, then **Run anyway**.
   - Click **Yes** on the permission prompt. That approval is required. The driver cannot be installed silently without it.
   - Click **Next**, keep the default folder, click **Install**, then **Finish**.
   - Reboot if the installer asks.
3. Open **Configure vJoy** from the Start menu.
   - Select device **1**.
   - Check **X, Y, Z, Rx, Ry, Rz, Slider, and Dial**.
   - Set buttons to **16**.
   - Set continuous POV hats to **1**.
   - Click **Apply**.
4. This PC already has the .NET 8 Desktop Runtime. On another PC, install it, or publish a self-contained build (below).

## Build and launch

From this folder:

```
dotnet build IndexFlightStick.sln -c Release
dotnet test IndexFlightStick.sln -c Release
```

Launch:

```
src\IndexFlightStick.App\bin\Release\net8.0-windows\IndexFlightStick.exe
```

Self-contained folder, if you do not want a separate .NET install:

```
dotnet publish src\IndexFlightStick.App\IndexFlightStick.App.csproj -c Release -r win-x64 --self-contained true -o dist
```

The first launch opens Settings. After that it stays in the notification area. Left-click the icon, or right-click it and choose Settings. If you do not see the icon, click the arrow by the clock.

## Default map

The right controller is the stick. The left is the throttle. The pose you are holding when a controller starts tracking becomes that hand's center. Right-click the tray icon and open Center. Recenter and Reset each list the hand and the axis: Right all, Right roll, Right pitch, Right yaw, Left all, and Left throttle. Recenter uses the pose that hand is holding now. Reset puts that axis back to the pose from when the controller started tracking. The same names are on the Live tab. If the left controller is the stick, the axis names follow that hand.

Stick axes are centered. Pulling the stick back (controller tip rises) moves pitch above center. Rolling right moves X above center. Twisting so the tip yaws right moves Z above center. Full travel is 55 degrees from center. The same tilt used to reach the stop at 35 degrees, so the stick now moves less for the same angle. Pitch, roll, and yaw use curve 0.8: the first part of the throw moves slowly, then the stick gets quicker and still reaches the stop. Throttle axes stay linear. The Axes tab has a throw slider (5° to 90°, default 55°) and a curve slider for pitch, for roll, and for yaw. Each curve slider's left end is snappier near center. Its right end is slower near center and snappier toward the stop. If a game or the Windows test window runs the wrong way, check Invert on that axis.

| Joystick | Source |
| --- | --- |
| X | Stick roll |
| Y | Stick pitch |
| Z | Stick yaw |
| Rx | Stick thumbstick X |
| Ry | Stick thumbstick Y |
| Rz | Throttle-hand roll |
| Slider | Throttle. Push that controller forward for full, pull it back for idle. |
| Dial | Throttle trigger, 0 to full |
| Hat | Stick trackpad, 8-way, only while touched |

| Button | Source |
| --- | --- |
| 1 | Stick trigger click |
| 2 | Stick grip |
| 3 | Stick A |
| 4 | Stick B |
| 5 | Throttle trigger click |
| 6 | Throttle grip |
| 7 | Throttle A |
| 8 | Throttle B |
| 9 | Stick thumbstick click |
| 10 | Stick trackpad click |
| 11 | Throttle thumbstick click |
| 12 | Throttle trackpad click |

With only one controller, that controller is the stick. Slider and Dial stay at 50% until a throttle controller is on (or at the last throttle value after it disconnects). Stick axes spring back to center when the stick controller disconnects, and its buttons release. The system button is not mapped, so the SteamVR menu still works.

Grip becomes a button at 70% squeeze. Deadzone is 4% on pitch and roll, 5% on yaw, and 12% on the thumbstick. Stick pitch, roll, and yaw use curve 0.8. Each has its own curve slider on the Axes tab. Move one right for a slower center, or left for a snappier center. Curve 0 is linear.

Swap which hand is the stick on the Device tab. Axis, button, invert, deadzone, curve, and one-way throttle ranges are on the Axes and Buttons tabs. Changes save to `%AppData%\IndexFlightStick\config.json`.

## Test

1. Start SteamVR and this app. The Live tab should show the controller.
2. Press Win+R, run `joy.cpl`, open the vJoy device, and click Properties. Close the SteamVR dashboard first; while it is open it keeps the thumbstick and trigger. Move the stick hand and confirm X, Y, and Z leave center. Move the stick thumbstick and confirm Rx and Ry leave center. Push the throttle hand forward and confirm Slider rises. Pull the throttle trigger and confirm Dial rises.
3. In a game, bind that joystick the way you would bind any HOTAS. No extra plugin is required.

Rx and Ry are the stick-hand thumbstick. Dial is the throttle-hand trigger. Move the thumbstick past the 12% deadzone before Rx and Ry leave center. A and B on each controller can press a vJoy button or a keyboard key. Set that on the Buttons tab. Quit any running Index Flight Stick and start the new exe so this build is the one in the tray.
