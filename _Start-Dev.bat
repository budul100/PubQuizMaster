@echo off

REM _Start-Dev.bat
REM Starts the PostgreSQL container required for debugging PubQuizMaster.
REM Pass --no-pause to skip the final pause.

setlocal

set COMPOSE_FILE=%~dp0docker-compose.dev.yml
set DB_USER=pubquizmaster
set DB_NAME=pubquizmaster
set MAX_WAIT=30

REM Check if Docker is running
docker info >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Docker is not running. Please start Docker Desktop first.
    goto failed
)

echo [INFO] Starting containers...
docker compose -f "%COMPOSE_FILE%" up -d
if errorlevel 1 (
    echo [ERROR] docker compose failed.
    goto failed
)

REM -h localhost checks TCP: during first-time initialization Postgres only listens on the socket
echo [INFO] Waiting for PostgreSQL to be ready...
set /a elapsed=0

:wait_db
docker compose -f "%COMPOSE_FILE%" exec -T db pg_isready -h localhost -U %DB_USER% -d %DB_NAME% >nul 2>&1
if not errorlevel 1 goto db_ready
if %elapsed% geq %MAX_WAIT% (
    echo [ERROR] PostgreSQL did not become ready within %MAX_WAIT% seconds.
    goto failed
)
timeout /t 2 /nobreak >nul
set /a elapsed+=2
goto wait_db

:db_ready
echo.
echo [OK] PostgreSQL --^> localhost:5434  ^(DB: %DB_NAME%, User: %DB_USER%^)
if not "%~1"=="--no-pause" pause
exit /b 0

:failed
if not "%~1"=="--no-pause" pause
exit /b 1
