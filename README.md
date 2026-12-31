# NetMeter — Internet usage monitor by app for Windows 10 and 11

[![Total downloads](https://img.shields.io/github/downloads/ar3003/NetMeter/total?label=Downloads&color=087F79)](https://github.com/ar3003/NetMeter/releases)

Which apps are using your internet data? NetMeter is a portable Windows network monitor that shows **download, upload and total data usage per application**. The biggest data users appear first. It works without an installer or a separate capture driver.

**[Download NetMeter.exe](https://github.com/ar3003/NetMeter/releases/latest/download/NetMeter.exe)** · [English guide](https://ar3003.github.io/NetMeter/) · [راهنمای فارسی و دانلود](https://ar3003.github.io/NetMeter/fa/)

## نمایش مصرف اینترنت هر برنامه در ویندوز ۱۰ و ۱۱

با نت‌متر ببینید کدام برنامه بیشترین حجم اینترنت را مصرف می‌کند. برای هر برنامه حجم دانلود، آپلود و مجموع مصرف از لحظهٔ شروع به‌صورت جداگانه نمایش داده می‌شود. برنامه بدون نصب اجرا می‌شود و وقتی پنجره را کوچک کنید، کنار ساعت ویندوز به کار ادامه می‌دهد.

![NetMeter showing per-app download, upload and total data on Windows with sample values](docs/netmeter-windows.png)

## How to track data usage by program

Press **Start** to begin at zero. **Stop** freezes the totals until you start again. The refresh interval defaults to 5 seconds and can be set from 1 to 300 seconds. To measure a workday, start in the morning and review the totals before exiting.

## Run

The default **System** theme follows the Windows app mode and accent color, adjusted for contrast. Use the palette beside the title to choose a light or dark theme in teal, blue or violet. Select **System** to follow Windows again. Changing the theme keeps current totals intact. The selection is saved per Windows user under `HKCU\Software\NetMeter`.

Minimize to keep NetMeter in the notification area. Right-click the tray icon and choose **Start** or **Stop** without opening the window. Double-click the icon to restore the window. The main window’s **X** offers **Minimize to tray**, **Exit** and **Cancel**. Choose **Exit** here or from the tray to quit.

The small info button beside **NetMeter** opens **About**, with a link to the [developer](https://github.com/ar3003).

Use Windows 10 or 11 with .NET Framework 4.8. Run the standalone EXE and approve the administrator prompt to start a Windows network trace. No Python, Npcap or installer is needed.

## What the numbers mean

**Unknown** means Windows reported traffic that NetMeter could not match to an application name. These rows show the process ID when available, the lookup status and the observed protocols. A process may have already exited when the event arrived. Windows can reuse process IDs.

- The table groups public TCP and UDP traffic by executable name. Multiple browser tabs and extensions can share one process.
- The display uses decimal units. Windows event sizes can differ from ISP billing or packet counters. VPNs and proxies can affect attribution.
- Session totals stay in memory. Closing the app stops the trace. The app does not save traffic logs.

## Build

Open **NetMeter.csproj** in Visual Studio with the .NET desktop workload and .NET Framework 4.8 targeting pack. Build Release to create **bin/Release/NetMeter.exe**.

Alternatively, on 64-bit Windows with the targeting pack, run `./Build.ps1` in PowerShell from this directory to build **NetMeter.exe** here.

## Optional smoke test

Run `./Build.ps1 -Test`, then run **TestUi.exe** as administrator. The test requests a Microsoft favicon to generate a small transfer. It writes **ui-test.txt** and **preview.png** locally. Check that the default is 5, both directions have traffic and a second Start shows 0 B. The preview may contain local process names.
