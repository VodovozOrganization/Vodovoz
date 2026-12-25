# aspnet-5-new-ssl-russianca

Базовый образ для воркеров уведомлений: наследуется от рабочего
`docker.vod.qsolution.ru:5100/aspnet-5-new-ssl:latest` и добавляет в системное
хранилище корневой сертификат НУЦ Минцифры (Russian Trusted Root CA).

Сертификат нужен для TLS-запросов к API MAX (`platform-api2.max.ru`): без него
образ получает `UntrustedRoot` и сообщения в MAX не доставляются.

## Сборка и публикация

Локально должен быть запущен Docker и выполнен вход в registry
`docker.vod.qsolution.ru:5100`.

```powershell
.\build.ps1
```

Или вручную:

```bash
docker build -t docker.vod.qsolution.ru:5100/aspnet-5-new-ssl-russianca:latest .
docker push docker.vod.qsolution.ru:5100/aspnet-5-new-ssl-russianca:latest
```

После публикации образа пересобрать `customer_notifications_worker` и
`Vodovoz.SmsInformerWorker` — оба используют этот образ как `ContainerBaseImage`.

## Проверка

```bash
docker run --rm --network traefik-public aspnet-5-new-ssl-russianca:latest \
  curl -sS -o /dev/null -w "%{http_code}\n" https://platform-api2.max.ru/me
```

Должен прийти HTTP-код (401 без токена), а не ошибка TLS.
