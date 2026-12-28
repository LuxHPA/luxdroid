#!/usr/bin/env bash

# SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
# SPDX-License-Identifier: GPL-3.0-or-later

# Builds the release APK of LuxDroid, signed with the release key, as <artifacts>/luxdroid.apk. <work> holds the
# build. The version name is <version>, the version code major × 10000 + minor × 100 + patch.
#
# <sources> holds the clones of luxdroid, luxoutput, luxplayer, luxapi, luxprotocol and luxdesign side by side;
# luxdroid/Directory.Build.local.props names the JDK, the Android SDK and NDK, and the Rust toolchain.
#
# Usage: deploy/package.sh <sources> <work> <artifacts> <version>
# Environment:
#   LUXDROID_KEYSTORE           the PKCS12 keystore holding the key luxdroid
#   LUXDROID_KEYSTORE_PASSWORD  the password of the keystore and of the key; the build reads it from the
#                               environment, so it appears on no command line and in no log
set -euo pipefail

if [ $# -ne 4 ]; then
  echo "usage: $0 <sources> <work> <artifacts> <version>" >&2
  exit 2
fi

command -v dotnet >/dev/null || { echo "missing: dotnet" >&2; exit 1; }
[ -f "${LUXDROID_KEYSTORE:-}" ] || { echo "LUXDROID_KEYSTORE does not name the keystore" >&2; exit 1; }
[ -n "${LUXDROID_KEYSTORE_PASSWORD:-}" ] || { echo "LUXDROID_KEYSTORE_PASSWORD is not set" >&2; exit 1; }

sources=$(cd "$1" && pwd)
for library in luxdroid/LuxDroid.slnx luxoutput/LuxOutput.slnx luxplayer/LuxPlayer.slnx luxapi/LuxApi.slnx \
  luxprotocol/LuxProtocol.slnx luxdesign/LuxDesign.slnx; do
  [ -f "$sources/$library" ] || { echo "missing repository in $sources: $(dirname "$library")" >&2; exit 1; }
done
repo="$sources/luxdroid"
mkdir -p "$2" "$3"
work=$(cd "$2" && pwd)
artifacts=$(cd "$3" && pwd)
version=$4

# Only the APK: the password from the environment does not sign an Android App Bundle.
publish="$work/publish"
rm -rf "$publish" "$work/artifacts"
dotnet publish "$repo/LuxDroid/LuxDroid.csproj" -nodeReuse:false -c Release -f net10.0-android \
  -p:Version="$version" -p:ApplicationDisplayVersion="$version" -p:AndroidPackageFormats=apk \
  -p:AndroidKeyStore=true -p:AndroidSigningKeyStore="$LUXDROID_KEYSTORE" -p:AndroidSigningKeyAlias=luxdroid \
  -p:AndroidSigningStorePass=env:LUXDROID_KEYSTORE_PASSWORD -p:AndroidSigningKeyPass=env:LUXDROID_KEYSTORE_PASSWORD \
  --artifacts-path "$work/artifacts" -o "$publish"

cp "$publish/io.github.luxhpa.luxdroid-Signed.apk" "$artifacts/luxdroid.apk"
echo "built $artifacts/luxdroid.apk"
