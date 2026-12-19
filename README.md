# LuxDroid

The Android app of [Lux High Precision Audio](https://luxhpa.github.io): a LuxDSP player on the phone, which plays
on a USB DAC through its own USB driver, on the built-in DAC or wherever Android plays media, and a
remote control of the music server through LuxDSP, with the administration of LuxDSP inside the app.

To download, install and use LuxDroid, see the app guide on
[luxhpa.github.io](https://luxhpa.github.io).

## Build

The app builds from the sources of `luxoutput`, `luxplayer`, `luxapi`, `luxprotocol` and
`luxdesign`, the design system, which the projects reference by relative path, so the six
repositories are cloned side by side. The build needs the .NET 10 SDK with the `maui-android`
workload, a JDK, the Android SDK and NDK, Rust through rustup with the `aarch64-linux-android`
target, and cargo-ndk.

`Directory.Build.local.props`, ignored by git, names the toolchains of the machine:
`JavaSdkDirectory`, `AndroidSdkDirectory`, `AndroidNdkDirectory` and `LuxRustToolchainDirectory`,
the `bin` folder of the Rust toolchain.

```sh
for repo in luxdroid luxoutput luxplayer luxapi luxprotocol luxdesign; do git clone https://github.com/LuxHPA/$repo.git; done
dotnet test luxdroid/LuxDroid.Tests
dotnet publish luxdroid/LuxDroid/LuxDroid.csproj -c Release -f net10.0-android
```

## License

GPL-3.0-or-later, see [LICENSE](LICENSE). The app carries the Geist fonts, under the SIL Open Font
License 1.1, and the Lucide icons, under the ISC License, from `luxdesign`; their licenses are in
the assets of the APK.
