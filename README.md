# Index Flight Stick

A Windows tray app that turns Valve Index controllers into one DirectInput joystick through SteamVR and vJoy. Games see a normal joystick. There is one mapping, not a profile per game.

The right controller is the stick. The left is the throttle. One controller alone is the stick. One base station is enough.

## Install

1. Install and start SteamVR. Leave it running.
2. Install vJoy 2.2.2.0 from `redist\vJoySetup_v2.2.2.0_Win10_Win11.exe`. If Windows blocks it, choose More info, then Run anyway, and approve the driver install. Reboot if the installer asks.
3. Open Configure vJoy. Select device 1. Enable X, Y, Z, Rx, Ry, Rz, Slider, Dial, and Wheel. Set 16 buttons and 1 continuous POV hat. Click Apply.
4. Build and start the app. The .NET 8 Desktop Runtime is required unless you publish a self-contained build.

```
dotnet build IndexFlightStick.sln -c Release
src\IndexFlightStick.App\bin\Release\net8.0-windows\IndexFlightStick.exe
```

The first launch opens Settings. After that the app stays in the notification area. Left-click the icon for Settings. If the icon is hidden, open the arrow by the clock.

## Default map

The pose you are holding when a controller starts tracking is that hand's center. Recenter and Reset are on the tray menu and the Live tab.

Stick pitch, roll, and yaw reach full travel at 55° from center. Each has its own throw and curve on the Axes tab. The curve is slower near center and quicker toward the stop (default 0.8).

| Joystick | Source |
| --- | --- |
| X | Stick roll |
| Y | Stick pitch |
| Z | Stick yaw |
| Rx | Stick thumbstick X |
| Ry | Stick thumbstick Y |
| Rz | Throttle roll |
| Slider | Throttle. Forward is full, back is idle. |
| Dial | Throttle trigger, released to full |
| Wheel | Stick trigger, released to full |
| Hat | Stick trackpad, while touched |

| Button | Source |
| --- | --- |
| 2 | Stick grip |
| 3 | Stick A |
| 4 | Stick B |
| 5 | Throttle trigger |
| 6 | Throttle grip |
| 7 | Throttle A |
| 8 | Throttle B |
| 9 | Stick thumbstick click |
| 10 | Stick trackpad click |
| 11 | Throttle thumbstick click |
| 12 | Throttle trackpad click |

A and B on each controller can send a vJoy button or a keyboard key. Set that on the Buttons tab. Grip becomes a button at 70% squeeze. Which hand is the stick is on the Device tab. Settings are saved in `%AppData%\IndexFlightStick\config.json`.
