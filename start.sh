#!/usr/bin/env bash
# Запуск повної версії EGER на Linux-сервері через Docker.
#   ./start.sh          — зібрати й запустити (за потреби встановить Docker і створить .env)
#   ./start.sh stop     — зупинити
#   ./start.sh restart  — перезапустити
#   ./start.sh logs     — журнал бекенда
#   ./start.sh status   — стан контейнерів
set -euo pipefail
cd "$(dirname "$0")"

say()  { printf '\033[1;32m==>\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33m!!\033[0m %s\n' "$*"; }
die()  { printf '\033[1;31mПомилка:\033[0m %s\n' "$*" >&2; exit 1; }

SUDO=""
[ "$(id -u)" -ne 0 ] && SUDO="sudo"

ensure_docker() {
    if ! command -v docker >/dev/null 2>&1; then
        warn "Docker не встановлено."
        if [ -t 0 ]; then
            read -r -p "Встановити Docker зараз через офіційний скрипт get.docker.com? [Y/n] " answer
            case "${answer:-y}" in [Yy]*|[Тт]*) ;; *) die "Без Docker повну версію не запустити." ;; esac
        fi
        command -v curl >/dev/null 2>&1 || { $SUDO apt-get update -qq && $SUDO apt-get install -y -qq curl; }
        say "Встановлюю Docker…"
        curl -fsSL https://get.docker.com | $SUDO sh
        [ -n "$SUDO" ] && $SUDO usermod -aG docker "$USER" || true
    fi

    # Одразу після встановлення група docker ще не діє, тож за потреби працюємо через sudo.
    if docker info >/dev/null 2>&1; then
        DOCKER="docker"
    else
        $SUDO systemctl start docker >/dev/null 2>&1 || true
        if docker info >/dev/null 2>&1; then
            DOCKER="docker"
        elif $SUDO docker info >/dev/null 2>&1; then
            DOCKER="$SUDO docker"
        else
            die "Docker встановлено, але служба не відповідає. Перевірте: sudo systemctl status docker"
        fi
    fi
    $DOCKER compose version >/dev/null 2>&1 || die "Немає плагіна docker compose. Встановіть пакет docker-compose-plugin."
}

random_secret() {
    if command -v openssl >/dev/null 2>&1; then
        openssl rand -base64 "$1" | tr -d '\n'
    else
        head -c "$1" /dev/urandom | base64 | tr -d '\n'
    fi
}

set_env() {
    # Значення base64 не містять символу |, тому він підходить як роздільник для sed.
    sed -i "s|^$1=.*|$1=$2|" .env
}

env_value() {
    grep -E "^$1=" .env 2>/dev/null | head -n1 | cut -d= -f2- | tr -d '\r' || true
}

NEW_ADMIN_PASSWORD=""
ensure_env() {
    if [ ! -f .env ]; then
        [ -f .env.example ] || die "Не знайдено .env.example. Запускайте скрипт з кореня репозиторію."
        say "Створюю .env з випадковими секретами…"
        tr -d '\r' < .env.example > .env
        chmod 600 .env
        set_env JWT_SECRET "$(random_secret 48)"
        NEW_ADMIN_PASSWORD="$(random_secret 18 | tr -dc 'A-Za-z0-9' | head -c 16)"
        set_env SEED_ADMIN_PASSWORD "$NEW_ADMIN_PASSWORD"
    fi
    [ -n "$(env_value JWT_SECRET)" ] || die "У .env порожній JWT_SECRET."
    [ -n "$(env_value SEED_ADMIN_PASSWORD)" ] || die "У .env порожній SEED_ADMIN_PASSWORD."
}

compose_files() {
    FILES=(-f docker-compose.yml)
    DOMAIN="$(env_value EGER_DOMAIN)"
    if [ -n "$DOMAIN" ]; then
        # Із доменом перед системою стає Caddy з HTTPS, і проксі стає два.
        FILES+=(-f docker-compose.prod.yml)
        [ "$(env_value FORWARD_LIMIT)" = "2" ] || { set_env FORWARD_LIMIT 2; warn "FORWARD_LIMIT змінено на 2 (Caddy + nginx)."; }
        URL="https://$DOMAIN"
        CHECK_URL="https://$DOMAIN"
    else
        IP="$(hostname -I 2>/dev/null | awk '{print $1}')"
        URL="http://${IP:-localhost}:8080"
        CHECK_URL="http://localhost:8080"
    fi
    if [ "$(env_value SMTP_HOST)" = "eger-mailpit" ]; then
        FILES+=(--profile dev)
    fi
}

wait_until_up() {
    say "Чекаю, поки система запуститься…"
    for _ in $(seq 1 60); do
        if curl -fsk -o /dev/null "$CHECK_URL"; then
            return 0
        fi
        sleep 3
    done
    warn "Система не відповіла за 3 хвилини. Подивіться журнал: ./start.sh logs"
    return 1
}

case "${1:-start}" in
    start)
        ensure_docker
        ensure_env
        compose_files
        say "Збираю й запускаю контейнери (перший раз це триває кілька хвилин)…"
        $DOCKER compose "${FILES[@]}" up -d --build
        if wait_until_up; then
            echo
            say "EGER працює: $URL"
            echo "    Адміністратор: $(env_value SEED_ADMIN_EMAIL)"
            if [ -n "$NEW_ADMIN_PASSWORD" ]; then
                echo "    Пароль:        $NEW_ADMIN_PASSWORD  (збережено в .env, запишіть його)"
            else
                echo "    Пароль:        див. SEED_ADMIN_PASSWORD у файлі .env"
            fi
            echo "    Демо-дані: у кабінеті адміністратора кнопка «Згенерувати тестові дані»."
            if [ -z "$(env_value TELEGRAM_BOT_TOKEN)$(env_value SMTP_HOST)$(env_value BREVO_API_KEY)" ]; then
                warn "Пошту й Telegram не налаштовано: коди 2FA не надсилатимуться (див. .env)."
            fi
        fi
        ;;
    stop)
        ensure_docker; ensure_env; compose_files
        $DOCKER compose "${FILES[@]}" down
        ;;
    restart)
        "$0" stop && "$0" start
        ;;
    logs)
        ensure_docker; ensure_env; compose_files
        $DOCKER compose "${FILES[@]}" logs -f --tail 100 eger-backend
        ;;
    status)
        ensure_docker; ensure_env; compose_files
        $DOCKER compose "${FILES[@]}" ps
        ;;
    *)
        die "Невідома команда «$1». Доступні: start, stop, restart, logs, status."
        ;;
esac
