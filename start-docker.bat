@echo off
chcp 65001 >nul
title EGER - запуск через Docker Desktop
cd /d "%~dp0"

where docker >nul 2>&1
if errorlevel 1 (
    echo Docker Desktop не знайдено.
    echo Встановіть його з https://www.docker.com/products/docker-desktop/
    echo або скористайтеся демоверсією без Docker ^(EGER-demo-windows.zip^).
    pause
    exit /b 1
)

docker info >nul 2>&1
if errorlevel 1 (
    echo Docker Desktop не запущено. Відкрийте його, дочекайтеся зеленого статусу
    echo "Engine running" і запустіть цей файл знову.
    pause
    exit /b 1
)

if not exist ".env" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\new-env.ps1"
    if errorlevel 1 (
        pause
        exit /b 1
    )
)

echo Збираю й запускаю контейнери. Перший раз це може тривати кілька хвилин...
docker compose up -d --build
if errorlevel 1 (
    pause
    exit /b 1
)

echo.
echo EGER запущено: http://localhost:8080
echo Пароль адміністратора - SEED_ADMIN_PASSWORD у файлі .env
echo Зупинити: docker compose down
start "" http://localhost:8080
pause
