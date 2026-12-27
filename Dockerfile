# TV Home: reproducible Android build in Docker.
# Copyright (c) 2026 Rakesh Kumar <rakkarajput@gmail.com>. All rights reserved.
#
#   docker build --target test -t tvhome-test .                 # build both APKs and run the APK checks
#   docker build --target apk --output type=local,dest=out .    # copy the APKs to ./out
#   docker compose run --rm build                               # same, through compose
#
# Stage "toolchain": .NET 11 SDK + Android workload + JDK 21 + Android SDK (licences accepted at build time).
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS toolchain
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    ANDROID_HOME=/opt/android-sdk \
    USER=root \
    JAVA_HOME=/usr/lib/jvm/java-21-openjdk-amd64
# Optional extra CA (only for networks behind an inspecting proxy):  --secret id=ca,src=ca.crt
RUN --mount=type=secret,id=ca,required=false \
    if [ -s /run/secrets/ca ]; then cp /run/secrets/ca /usr/local/share/ca-certificates/extra-ca.crt; fi \
 && apt-get update \
 && apt-get install -y --no-install-recommends openjdk-21-jdk-headless unzip ca-certificates-java \
 && update-ca-certificates \
 && rm -rf /var/lib/apt/lists/*
RUN dotnet workload install android --skip-manifest-update
# Restore and let the Android workload download exactly the SDK parts this project needs.
WORKDIR /src
COPY src/RakeshTvLauncher.csproj ./
RUN dotnet build RakeshTvLauncher.csproj -t:InstallAndroidDependencies -f net11.0-android \
      -p:AndroidSdkDirectory=$ANDROID_HOME -p:JavaSdkDirectory=$JAVA_HOME -p:AcceptAndroidSDKLicenses=True \
 && dotnet restore RakeshTvLauncher.csproj

# Stage "build": the universal APK (32 + 64-bit) and the 32-bit APK.
# Signing: pass your PC's debug.keystore as a build secret so Docker APKs update the copy already on the TV:
#   docker build --secret id=keystore,src="%LOCALAPPDATA%\Xamarin\Mono for Android\debug.keystore" ...
# Without it, the container makes its own key and the TV needs the old copy uninstalled first.
FROM toolchain AS build
COPY src/ ./
RUN --mount=type=secret,id=keystore,required=false \
    set -e; \
    KS="$HOME/.local/share/Xamarin/Mono for Android"; \
    if [ -s /run/secrets/keystore ]; then mkdir -p "$KS"; cp /run/secrets/keystore "$KS/debug.keystore"; echo "signing with the supplied keystore"; fi; \
    P="-c Release -p:AndroidSdkDirectory=$ANDROID_HOME -p:JavaSdkDirectory=$JAVA_HOME -nologo -v:q"; \
    dotnet build RakeshTvLauncher.csproj $P; \
    mkdir -p /out; cp bin/Release/net11.0-android/com.rakesh.tvlauncher-Signed.apk /out/TVHome-universal.apk; \
    dotnet build RakeshTvLauncher.csproj $P -p:RuntimeIdentifiers=android-arm; \
    cp bin/Release/net11.0-android/com.rakesh.tvlauncher-Signed.apk /out/TVHome-arm32.apk; \
    ls -l /out

# Stage "test": checks that each APK is installable and will start as a Home screen (see tests/apk-check.sh).
FROM build AS test
COPY tests/apk-check.sh /tests/apk-check.sh
RUN bash /tests/apk-check.sh /out

# Stage "apk": only the APKs, for --output.
FROM scratch AS apk
COPY --from=test /out/ /
