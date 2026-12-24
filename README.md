# English Studio

Сайт студии английского языка. На главной странице можно оставить заявку или перейти в кабинет. [Роли, уроки и данные](docs/english-studio/README.md).

## Запуск

Нужны Docker и Docker Compose. Используйте пустую базу PostgreSQL. Для переноса из прежней ERP потребуется отдельный импорт, новая начальная миграция несовместима со старой схемой.

1. Скопируйте `.env.example` в `.env` и задайте случайный POSTGRES_PASSWORD.
2. Для первого преподавателя задайте APP_BIND=127.0.0.1 и ALLOW_TEACHER_SIGNUP=true. Запустите `docker compose up -d --build`.
3. Через локальный доступ откройте `/english/login?role=teacher&mode=register` и создайте аккаунт. Преподавателям видны все заявки.
4. Верните ALLOW_TEACHER_SIGNUP=false, настройте APP_BIND и повторите `docker compose up -d`. HTTP по умолчанию слушает порт 80. Для передачи паролей через интернет настройте HTTPS.

Для существующего контейнера Nginx добавьте в .env переменные COMPOSE_FILE=docker-compose.yml:compose.nginx.yml и NGINX_NETWORK с именем сети прокси. Подключите deploy/lumenus.conf в контексте http Nginx. В этом режиме приложение доступно через прокси.

Тома pgdata, appkeys и uploads содержат базу, ключи защиты данных и фотографии уроков. Сохраняйте их при обновлении. Для восстановления пароля задайте PUBLIC_ORIGIN с адресом сайта по HTTPS, SMTP_HOST, SMTP_PORT, SMTP_FROM и данные авторизации SMTP_USER, SMTP_PASSWORD. Сервер должен поддерживать STARTTLS.
