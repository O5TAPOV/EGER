@echo off
chcp 65001 >nul
title EGER - демонстраційна версія
rem Усі файли програми лежать у підпапці app, а тут лише цей файл і README.txt,
rem щоб одразу було видно, що запускати.
cd /d "%~dp0app"

if not exist "Eger.Api.exe" (
    echo Не знайдено app\Eger.Api.exe.
    echo Спершу розпакуйте архів повністю ^(правою кнопкою - "Витягти все"^),
    echo а потім запустіть START_EGER.bat з розпакованої папки.
    pause
    exit /b 1
)

rem Якщо минулого разу вікно закрили аварійно, прибираємо залишений процес бази з цієї папки.
powershell -NoProfile -Command "Get-Process mongod -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '%~dp0app\*' } | Stop-Process -Force" >nul 2>&1

set EGER_DEMO=true
set ASPNETCORE_URLS=http://localhost:5080

echo Запуск EGER. Перший старт може тривати до хвилини...
Eger.Api.exe
if errorlevel 1 (
    echo.
    echo Систему зупинено з помилкою.
    echo Найчастіша причина: порт 5080 зайнятий іншою програмою.
    pause
)
