#!/usr/bin/env bash
# Збирає демоверсію для Windows без Docker: dist-demo/EGER-demo-windows.zip.
# Працює на Linux. Якщо .NET SDK 8 чи Node.js 22 не встановлено, бере їх із Docker-образів.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$ROOT/dist-demo"
STAGE="$OUT/EGER-demo-windows"
APP="$STAGE/app"
cd "$ROOT"

rm -rf "$OUT"
mkdir -p "$APP"

echo "==> Збірка фронтенду"
if command -v npm >/dev/null 2>&1; then
    (cd frontend && npm ci --no-audit --no-fund && npm run build)
else
    docker run --rm -v "$ROOT/frontend":/app -w /app node:22 sh -c "npm ci --no-audit --no-fund && npm run build"
fi

echo "==> Публікація бекенда під Windows (self-contained, win-x64)"
PUBLISH_ARGS=(publish backend/src/Eger.Api/Eger.Api.csproj -c Release -r win-x64 --self-contained -p:DebugType=none)
if command -v dotnet >/dev/null 2>&1; then
    dotnet "${PUBLISH_ARGS[@]}" -o "$APP"
else
    docker run --rm -v "$ROOT":/src -w /src mcr.microsoft.com/dotnet/sdk:8.0 \
        dotnet "${PUBLISH_ARGS[@]}" -o /src/dist-demo/EGER-demo-windows/app
fi

echo "==> Складання архіву"
cp -r frontend/dist "$APP/wwwroot"
# Інструменти імпорту й експорту MongoDB демо не потрібні: мінус ~40 МБ.
rm -f "$APP/mongoimport.exe" "$APP/mongoexport.exe"
# У корені архіву лише файл запуску й інструкція, решта — у папці app.
cp demo/windows/START_EGER.bat demo/windows/README.txt "$STAGE/"

cd "$OUT"
if command -v zip >/dev/null 2>&1; then
    zip -qr -9 EGER-demo-windows.zip EGER-demo-windows
else
    python3 -m zipfile -c EGER-demo-windows.zip EGER-demo-windows
fi
echo "==> Готово: $OUT/EGER-demo-windows.zip ($(du -h EGER-demo-windows.zip | cut -f1))"
